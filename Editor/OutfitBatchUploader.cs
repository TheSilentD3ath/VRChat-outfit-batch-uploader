// ============================================================
//  VRC Outfit Batch Uploader
//  Window: Tools > Shiro > Outfit Batch Uploader
//
//  Automates uploading multiple VRChat avatar outfits that live
//  as children of a single "Outfits" parent in your scene.
//  For each outfit the tool switches tags (Untagged / EditorOnly),
//  sets the PipelineManager blueprintId, applies per-outfit
//  blendshape overrides, and triggers the VRC SDK build + upload.
//
//  Per-avatar / per-outfit data lives in the project
//  (ProjectSettings/ShiroOutfit_data.json — see OutfitProjectData.cs);
//  window preferences and Express defaults live in EditorPrefs.
// ============================================================

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.Core;
using VRC.SDK3.Avatars.Components;

namespace ShiroTools
{
    public partial class OutfitBatchUploader : EditorWindow
    {
        // ---- Constants ----
        private const string PREFS_PARENT_NAME   = "ShiroOutfitUploader_OutfitsParentName";
        private const string PREFS_SOUND_ENABLED = "ShiroOutfitUploader_SoundEnabled";
        private const string PREFS_GO_ON         = "ShiroOutfitUploader_GoOnAfterErrors";
        private const string DEFAULT_PARENT_NAME = "Outfits";
        private const string SOUND_ASSET_PATH    = "Assets/ShiroTools/Editor/Sounds/UI Confirm Sound.mp3";

        private const string PREFS_VERSION_MODE = "ShiroOutfitUploader_VersionMode"; // 0 = replace description, 1 = append "v<version>" line

        // ---- Blueprint ID validation ----
        private static readonly System.Text.RegularExpressions.Regex BLUEPRINT_ID_REGEX =
            new System.Text.RegularExpressions.Regex(
                @"^avtr_[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$");

        private static bool IsValidBlueprintId(string id) =>
            !string.IsNullOrWhiteSpace(id) && BLUEPRINT_ID_REGEX.IsMatch(id.Trim());

        // ---- State ----
        [SerializeField] private GameObject _avatarRoot;
        private List<GameObject>     _avatarsInScene   = new List<GameObject>();
        [SerializeField] private SkinnedMeshRenderer _skinRenderer;
        private GameObject           _outfitsParent;
        private GameObject           _uiStateAvatar;    // which avatar the name-keyed UI caches belong to
        private List<OutfitEntry>    _outfits          = new List<OutfitEntry>();
        private string               _outfitsParentName = DEFAULT_PARENT_NAME;
        private Vector2              _scroll;
        [SerializeField] private int _mainPage;
        private bool               _soundEnabled;
        private bool               _goOnAfterErrors;   // the batch asks nothing after an error and waits out an outage
        private string             _avatarVersion    = "";
        private string             _statusMessage    = "";
        private MessageType        _statusType       = MessageType.Info;

        // ---- Per-repaint caches (avoid registry reads in OnGUI) ----
        private int _versionMode;                        // 0 = replace desc, 1 = append line

        // ---- Cached GUIContent (avoid per-row allocations every repaint) ----
        private static readonly GUIContent GC_VRAM  = new GUIContent("VRAM", "Optimize this outfit's textures (compression + resolution)");
        private static readonly GUIContent GC_THUMB = new GUIContent("Thumb", "Capture & upload a new VRChat thumbnail for this outfit (with preview — nothing else is rebuilt)");
        private static readonly GUIContent GC_PICK  = new GUIContent("▾", "Pick from your VRChat avatars");
        private static readonly GUIContent GC_CLOUD = new GUIContent("☁ IDs", "Fetch your avatars from VRChat and auto-match Blueprint IDs to outfits by name");
        private static readonly GUIContent GC_DRYRUN = new GUIContent("Dry run", "Checks everything the batch would check (IDs, platforms, budgets, …) without uploading anything.");
        private static readonly GUIContent GC_GO_ON = new GUIContent("Go on after errors",
            "For a batch you do not watch. After an error from the SDK or the network, it goes on with the next outfit instead of asking you. " +
            "If VRChat does not answer, the upload waits and tries again every minute. The question about your rights still needs you.");
        private static readonly GUIContent GC_LOG = new GUIContent("Log", "Open the upload log: the result of every upload and how long each step took.");

        // ---- Styles (lazy init) ----
        private GUIStyle _headerStyle;
        private GUIStyle _activeRowStyle;
        private GUIStyle _inactiveRowStyle;
        private Texture2D _activeRowTex;   // generated background — this window owns its lifetime
        private bool     _stylesInited;

        // ============================================================
        [MenuItem("Tools/Shiro/Outfit Batch Uploader")]
        public static void ShowWindow()
        {
            var w = GetWindow<OutfitBatchUploader>("Outfit Uploader");
            w.minSize = new Vector2(440, 340);
        }

        // ============================================================
        private void OnEnable()
        {
            _outfitsParentName = EditorPrefs.GetString(PREFS_PARENT_NAME, DEFAULT_PARENT_NAME);
            _soundEnabled      = EditorPrefs.GetBool(PREFS_SOUND_ENABLED, true);
            _goOnAfterErrors   = EditorPrefs.GetBool(PREFS_GO_ON, false);
            _versionMode       = EditorPrefs.GetInt(PREFS_VERSION_MODE, 0);
            _motionBlur        = EditorPrefs.GetBool(PREFS_MOTION_BLUR, true);
            InitOnboardingState();
            LoadStudioPrefs();
            ScanScene();
            EditorSceneManager.sceneOpened += OnSceneOpened;
            EditorApplication.hierarchyChanged += OnHierarchyChangedInvalidate;
            WatchForEdits(_studioOpen);

            // A platform switch or script reload may have interrupted a batch, or come right after its end.
            PickUpRunAfterReload();

            // Resume a new-avatar (Express) upload if a domain reload interrupted it
            TryResumeExpress();
        }

        private void OnDisable()
        {
            EditorSceneManager.sceneOpened -= OnSceneOpened;
            EditorApplication.hierarchyChanged -= OnHierarchyChangedInvalidate;
            EditorApplication.update -= HandleResumeExpress;
            EditorApplication.update -= ResumeRunTick;
            EditorApplication.update -= AnnounceRunWhenReady;
            WatchForEdits(false);
            DropPictures();
            StopVramPump();
            StopScrollAnim();
            DisposeStyles();
            // A running batch is left alone here: OnDisable also fires when the window is docked and
            // when scripts reload. A real close is handled in OnDestroy.
        }

        /// <summary>Only fires when the window is really closed. A batch would go on without anyone seeing it
        /// or being able to stop it, so it ends here. What was uploaded stays recorded.</summary>
        private void OnDestroy()
        {
            _checksWanted?.Cancel();
            CancelRun();
        }

        /// <summary>Scene structure changed → cached VRAM values and budget buckets are stale.</summary>
        private void OnHierarchyChangedInvalidate()
        {
            _items = null;
            ClearVramCache();
            MarkBudgetsDirty();
            _hierarchyChanged = true;
            if (OnboardingCardVisible) RefreshForOnboarding();
        }

        private void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            ScanScene();
            Repaint();
        }


        // ============================================================
        //  Scene scanning
        // ============================================================

        /// <summary>
        /// Full scene scan: refreshes the avatar dropdown list.
        /// If only one avatar exists it is auto-selected.
        /// If the previously selected avatar is still in the scene it stays selected.
        /// </summary>
        private void ScanScene()
        {
            _outfitsParent = null;
            _outfits.Clear();

            _avatarsInScene = FindObjectsOfType<VRCAvatarDescriptor>()
                .Select(d => d.gameObject)
                .ToList();

            // Keep previous selection if still valid, otherwise auto-select if unique
            if (_avatarRoot == null || !_avatarsInScene.Contains(_avatarRoot))
                _avatarRoot = _avatarsInScene.Count == 1 ? _avatarsInScene[0] : null;

            if (_avatarRoot != null)
            {
                AutoDetectSkin();
                RebuildOutfitList();
                LoadAvatarVersion();
            }
        }

        private void SelectAvatar(GameObject avatar)
        {
            _avatarRoot = avatar;
            AutoDetectSkin();
            RebuildOutfitList();
            LoadAvatarVersion();
        }

        /// <summary>Finds the first SkinnedMeshRenderer that is a direct child of the avatar root
        /// and has blendshapes — typically the body/skin mesh.</summary>
        private void AutoDetectSkin()
        {
            // Keep a serialized/manual selection only while it belongs to the selected avatar.
            // Otherwise an avatar switch could keep editing the previous avatar's renderer.
            if (_skinRenderer != null && _avatarRoot != null &&
                (_skinRenderer.gameObject == _avatarRoot || _skinRenderer.transform.IsChildOf(_avatarRoot.transform)))
                return;
            _skinRenderer = null;
            if (_avatarRoot == null) { _skinRenderer = null; return; }

            // Prefer a direct child with blendshapes named "Body" or similar
            foreach (Transform child in _avatarRoot.transform)
            {
                var smr = child.GetComponent<SkinnedMeshRenderer>();
                if (smr != null && smr.sharedMesh != null && smr.sharedMesh.blendShapeCount > 0)
                {
                    _skinRenderer = smr;
                    return;
                }
            }
            // Fallback: any descendant with blendshapes
            foreach (var smr in _avatarRoot.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (smr.sharedMesh != null && smr.sharedMesh.blendShapeCount > 0)
                {
                    _skinRenderer = smr;
                    return;
                }
            }
            _skinRenderer = null;
        }

        /// <summary>
        /// Every per-outfit cache and UI state in this tool is keyed by the outfit NAME, and
        /// outfit names repeat across avatars ("Casual", "Swim", …). Switching avatars must
        /// therefore drop them, or the new avatar inherits the previous one's VRAM numbers,
        /// budget buckets, expanded rows — and its Express/Advanced draft, which decides the
        /// name, description and content tags a brand-new avatar is published with.
        /// Guarded on the avatar actually changing so retyping the outfits-parent name
        /// (which also rebuilds the list) does not throw away open drafts.
        /// </summary>
        private void ResetPerAvatarUiStateIfAvatarChanged()
        {
            if (_uiStateAvatar == _avatarRoot) return;
            _uiStateAvatar = _avatarRoot;

            ResetItemUiState();
            ResetFaceEmoUiState();
            ResetNewSetupUiState();
            ResetVariantUiState();
            ResetStudioForAvatar();
            ClearVramCache();
            MarkBudgetsDirty();
        }

        /// <summary>
        /// Rebuilds the outfit list from the currently selected avatar root.
        /// Call this whenever the avatar selection or outfits-parent-name changes.
        /// </summary>
        private void RebuildOutfitList()
        {
            // The rows are recreated below. Remember what was open — same avatar only, outfit
            // names repeat across avatars — or adding a variant (and every hierarchy change while
            // the onboarding card is up) collapses the very row someone is working in.
            Dictionary<string, OutfitEntry> previousRows = null;
            if (_uiStateAvatar == _avatarRoot && _outfits.Count > 0)
            {
                previousRows = new Dictionary<string, OutfitEntry>();
                foreach (var o in _outfits)
                    if (o != null && o.Name != null) previousRows[o.Name] = o;
            }

            ResetPerAvatarUiStateIfAvatarChanged();

            _outfitsParent = null;
            _outfits.Clear();
            OwnChecksDue();

            if (_avatarRoot == null) return;

            var outfitsTransform = FindDeepChild(_avatarRoot.transform, _outfitsParentName);
            if (outfitsTransform == null) return;
            _outfitsParent = outfitsTransform.gameObject;

            // Data is scoped by avatar name inside the project-local JSON store
            // (ProjectSettings/ShiroOutfit_data.json — survives plugin updates).
            string avatarKey = _avatarRoot.name;

            foreach (Transform child in _outfitsParent.transform)
            {
                var data = OutfitProjectData.GetOutfit(avatarKey, child.gameObject.name);
                var entry = new OutfitEntry
                {
                    Go             = child.gameObject,
                    Name           = child.gameObject.name,
                    Data           = data,
                    BlueprintId    = (data.blueprintId ?? "").Trim(),
                    IncludeInBatch = data.includeInBatch,
                    BuildWindows   = data.buildWindows,
                    BuildAndroid   = data.buildAndroid,
                    BuildIOS       = data.buildIOS
                };
                LoadBlendShapes(entry);
                KeepRowUiState(previousRows, entry);
                _outfits.Add(entry);

                // Variants: same outfit object, own name / items / Blueprint ID. Blendshapes are
                // the base's own dictionary instance, so edits on the base apply to them at once.
                foreach (var vd in OutfitProjectData.GetVariants(avatarKey, entry.Name))
                {
                    var variant = new OutfitEntry
                    {
                        Go             = entry.Go,
                        Name           = vd.name,
                        BaseName       = entry.Name,
                        VariantName    = vd.variantName,
                        Data           = vd,
                        BlueprintId    = (vd.blueprintId ?? "").Trim(),
                        IncludeInBatch = vd.includeInBatch,
                        BuildWindows   = entry.BuildWindows,
                        BuildAndroid   = entry.BuildAndroid,
                        BuildIOS       = entry.BuildIOS,
                        BlendShapes    = entry.BlendShapes
                    };
                    KeepRowUiState(previousRows, variant);
                    _outfits.Add(variant);
                }
            }
        }

        /// <summary>Carries the fold-out / search / scroll state of a row over to its rebuilt
        /// entry (matched by outfit name). No-op for a row that did not exist before.</summary>
        private static void KeepRowUiState(Dictionary<string, OutfitEntry> previousRows, OutfitEntry entry)
        {
            if (previousRows == null || entry.Name == null) return;
            if (!previousRows.TryGetValue(entry.Name, out var old)) return;

            entry.DetailsExpanded    = old.DetailsExpanded;
            entry.BlendShapeExpanded = old.BlendShapeExpanded;
            entry.BlendShapeSearch   = old.BlendShapeSearch;
            entry.BlendShapeScroll   = old.BlendShapeScroll;
        }

        private static Transform FindDeepChild(Transform parent, string name)
        {
            foreach (Transform child in parent)
            {
                if (child.name == name) return child;
                var found = FindDeepChild(child, name);
                if (found != null) return found;
            }
            return null;
        }

        private void LoadAvatarVersion()
        {
            _avatarVersion = "";
            string mainId = GetMainBlueprintId();
            if (!string.IsNullOrEmpty(mainId))
            {
                _avatarVersion = AvatarVersionManager.GetVersion(mainId);
            }
        }

        private string GetMainBlueprintId()
        {
            if (_avatarRoot == null) return null;
            var pm = _avatarRoot.GetComponentInChildren<PipelineManager>();
            if (pm != null && !string.IsNullOrWhiteSpace(pm.blueprintId))
            {
                return pm.blueprintId;
            }

            // No ID on the avatar — normal while an entry that was never uploaded is active
            // (ActivateOutfit clears it) and during Express. The Base Version row hangs on this
            // ID: without a stand-in the row vanished, the next rescan emptied the version, and
            // the following batch stamped none. Any uploaded outfit can stand in.
            foreach (var o in _outfits)
                if (o != null && IsValidBlueprintId(o.BlueprintId)) return o.BlueprintId;
            return null;
        }

        // ============================================================
        //  GUI
        // ============================================================
        private void OnGUI()
        {
            if (_studioOpen) return;   // the new view covers the window, see OutfitStudioHost.cs
            InitStyles();

            if (Event.current.type == EventType.Repaint)
                _nestedScrollScreenRects.Clear();
            HandleSmoothScrollEvent();
            _tipsDrawnThisPass.Clear();
            // One value for the whole pass — the card's buttons change it only after the pass.
            bool showOnboarding = OnboardingCardVisible;

            // ---- Header ----
            EditorGUILayout.Space(8);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("VRC Outfit Batch Uploader", _headerStyle);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(new GUIContent("New view", "Try the interface of the next version. It checks your outfits for real " +
                        "but only simulates uploads. You can come back at any time."),
                        EditorStyles.miniButton, GUILayout.Width(66)))
                    AfterGui(EnterStudio);
                if (GUILayout.Button(new GUIContent("?", "Show the introduction again"),
                        EditorStyles.miniButton, GUILayout.Width(24)))
                    AfterGui(RestartOnboarding);
            }
            EditorGUILayout.Space(4);

            DrawTopBar();
            EditorGUILayout.Space(4);
            DrawSeparator();

            DrawMainPageTabs();
            EditorGUILayout.Space(4);

            if (_mainPage == 2)
            {
                DrawNewOutfitSetupSection(true);
                return;
            }

            // New users get the guide where the bare "no Outfits parent" warning used to be,
            // and keep it above the list until the first outfit is connected to VRChat.
            if (showOnboarding)
            {
                DrawOnboardingCard();
                EditorGUILayout.Space(4);
            }

            if (_outfitsParent == null)
            {
                if (!showOnboarding) DrawNoOutfitsMessage();
                return;
            }

            DrawOutfitPage(_mainPage == 1);
        }

        private void DrawMainPageTabs()
        {
            int newCount = _outfits.Count(o => o != null && o.Go != null && string.IsNullOrWhiteSpace(o.BlueprintId));
            string newLabel = newCount > 0 ? $"New Outfit ({newCount})" : "New Outfit";
            _mainPage = GUILayout.Toolbar(
                Mathf.Clamp(_mainPage, 0, 2),
                new[] { "Outfits", newLabel, "Defaults" },
                GUILayout.Height(24));
        }

        private void DrawOutfitPage(bool setupOnly)
        {
            var visibleOutfits = setupOnly
                ? _outfits.Where(o => o != null && o.Go != null && string.IsNullOrWhiteSpace(o.BlueprintId)).ToList()
                : _outfits;

            if (setupOnly)
            {
                if (visibleOutfits.Count == 0)
                {
                    EditorGUILayout.HelpBox(
                        "All detected outfits already have a Blueprint ID. New outfits will appear here until their first upload is configured.",
                        MessageType.Info);
                }
                else
                {
                    EditorGUILayout.HelpBox(
                        "These outfits still need their first upload. Use Express for the saved defaults or Advanced for a one-time override.",
                        MessageType.Info);
                }
            }

            // ---- Outfit list ----
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(
                    setupOnly
                        ? $"New outfits ({visibleOutfits.Count})  —  parent: \"{_outfitsParent.name}\""
                        : $"Outfits ({_outfits.Count})  —  parent: \"{_outfitsParent.name}\"",
                    EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                EditorGUI.BeginChangeCheck();
                _motionBlur = EditorGUILayout.ToggleLeft(
                    new GUIContent("💨", "Motion blur while the list glides (purely cosmetic — turn off if you hate fun)"),
                    _motionBlur, GUILayout.Width(38));
                if (EditorGUI.EndChangeCheck())
                    EditorPrefs.SetBool(PREFS_MOTION_BLUR, _motionBlur);
                using (new EditorGUI.DisabledScope(setupOnly || IsBusy))
                {
                    EditorGUILayout.LabelField("Include in batch:", EditorStyles.miniLabel, GUILayout.Width(96));
                    if (GUILayout.Button("All", EditorStyles.miniButton, GUILayout.Width(40)))  SetIncluded(_outfits, true);
                    if (GUILayout.Button("None", EditorStyles.miniButton, GUILayout.Width(44))) SetIncluded(_outfits, false);
                }
            }
            EditorGUILayout.Space(4);

            _ghostCapture = _motionBlur && _scrollAnimActive;
            if (Event.current.type == EventType.Repaint) _ghostRows.Clear();

            _listSetupOnly = setupOnly;
            _scroll = EditorGUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));
            for (int i = 0; i < visibleOutfits.Count; i++)
                DrawOutfitRow(visibleOutfits[i]);
            DrawScrollGhosts();
            EditorGUILayout.EndScrollView();
            if (Event.current.type == EventType.Repaint)
                _mainListScreenRect = GUIUtility.GUIToScreenRect(GUILayoutUtility.GetLastRect());

            DrawSeparator();
            DrawBatchSection();
            EditorGUILayout.Space(4);
        }

        // ---- Top bar ----
        private void DrawTopBar()
        {
            // Row 1: Avatar object field + refresh
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Avatar root:", GUILayout.Width(82));

                // Locked while something is uploaded: the run works on this avatar.
                using (new EditorGUI.DisabledScope(IsBusy))
                {
                    EditorGUI.BeginChangeCheck();
                    var picked = (GameObject)EditorGUILayout.ObjectField(
                        _avatarRoot, typeof(GameObject), true);
                    if (EditorGUI.EndChangeCheck())
                    {
                        // Validate: must have a VRCAvatarDescriptor
                        if (picked != null && picked.GetComponentInChildren<VRCAvatarDescriptor>() == null)
                            Debug.LogWarning("[OutfitBatchUploader] Selected object has no VRCAvatarDescriptor.");
                        else
                            SelectAvatar(picked);
                    }

                    if (GUILayout.Button("↺", EditorStyles.miniButton, GUILayout.Width(24)))
                        ScanScene();
                }

                using (new EditorGUI.DisabledScope(IsBusy || _isFetchingAvatars))
                {
                    if (GUILayout.Button(GC_CLOUD, EditorStyles.miniButton, GUILayout.Width(48)))
                        Begin(FetchAndMatchAsync());
                }
            }

            // Row 2: Quick-select buttons if multiple avatars are in the scene
            if (_avatarsInScene.Count > 1)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Quick pick:", GUILayout.Width(82));
                    foreach (var av in _avatarsInScene)
                    {
                        bool isCurrent = av == _avatarRoot;
                        using (new EditorGUI.DisabledScope(isCurrent || IsBusy))
                        {
                            if (GUILayout.Button(av.name, EditorStyles.miniButton))
                                SelectAvatar(av);
                        }
                    }
                }
            }

            // Row 3: Skin mesh (SkinnedMeshRenderer with blendshapes)
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Avatar skin:", GUILayout.Width(82));
                EditorGUI.BeginChangeCheck();
                _skinRenderer = (SkinnedMeshRenderer)EditorGUILayout.ObjectField(
                    _skinRenderer, typeof(SkinnedMeshRenderer), true);
                if (EditorGUI.EndChangeCheck() && _skinRenderer != null)
                {
                    // Show blendshape count as confirmation
                    int bsCount = _skinRenderer.sharedMesh != null ? _skinRenderer.sharedMesh.blendShapeCount : 0;
                    SetStatus($"Skin: {_skinRenderer.name}  ({bsCount} blendshapes)", MessageType.Info);
                }
            }

            // Row 4: Outfits parent name
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Outfits parent:", GUILayout.Width(82));
                EditorGUI.BeginChangeCheck();
                // Delayed: commits on Enter / focus loss. A live field rebuilt the entire outfit
                // list on every keystroke, and half-typed names ("Outfi") match nothing — the
                // list blanked out while you were still typing.
                _outfitsParentName = EditorGUILayout.DelayedTextField(_outfitsParentName);
                if (EditorGUI.EndChangeCheck())
                {
                    EditorPrefs.SetString(PREFS_PARENT_NAME, _outfitsParentName);
                    RebuildOutfitList();
                }
            }

            // Row 5: Version
            string mainId = GetMainBlueprintId();
            if (!string.IsNullOrEmpty(mainId))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Base Version:", GUILayout.Width(82));
                    EditorGUI.BeginChangeCheck();
                    // Delayed: SetVersion rewrites ShiroOutfit_versions.json atomically
                    // (temp file + File.Replace + .bak). Per keystroke that is one full
                    // rewrite per character typed.
                    _avatarVersion = EditorGUILayout.DelayedTextField(_avatarVersion);
                    if (EditorGUI.EndChangeCheck())
                    {
                        AvatarVersionManager.SetVersion(mainId, _avatarVersion);
                    }

                    EditorGUI.BeginChangeCheck();
                    _versionMode = EditorGUILayout.Popup(_versionMode, new[]
                    {
                        "replaces description",
                        "appends \"v…\" line"
                    }, GUILayout.Width(140));
                    if (EditorGUI.EndChangeCheck())
                        EditorPrefs.SetInt(PREFS_VERSION_MODE, _versionMode);
                }
            }
        }

        // ---- No outfits message ----
        private void DrawNoOutfitsMessage()
        {
            EditorGUILayout.Space(8);
            if (_avatarRoot == null)
                EditorGUILayout.HelpBox(
                    _avatarsInScene.Count == 0
                        ? "No avatar with a VRCAvatarDescriptor found in the scene.\nOpen your avatar scene and click ↺."
                        : "Select an avatar root in the field above.",
                    MessageType.Warning);
            else
                EditorGUILayout.HelpBox(
                    $"No child named \"{_outfitsParentName}\" found under \"{_avatarRoot.name}\".\n" +
                    "Check the outfits parent name above, or drag the correct parent object directly into the field.",
                    MessageType.Warning);
        }

        // ---- Changing what is saved about an outfit ----
        private static void SetIncluded(IEnumerable<OutfitEntry> outfits, bool include)
        {
            foreach (var o in outfits)
            {
                if (o == null) continue;
                o.IncludeInBatch = include;
                if (o.Data != null) o.Data.includeInBatch = include;
            }
            OutfitProjectData.Save();
        }

        private static void SaveBlueprintId(OutfitEntry entry, string id)
        {
            entry.BlueprintId = (id ?? "").Trim();
            if (entry.Data != null) { entry.Data.blueprintId = entry.BlueprintId; OutfitProjectData.Save(); }
        }

        private void SavePlatforms(OutfitEntry entry)
        {
            if (entry.Data == null) return;
            entry.Data.buildWindows = entry.BuildWindows;
            entry.Data.buildAndroid = entry.BuildAndroid;
            entry.Data.buildIOS     = entry.BuildIOS;
            SyncVariantPlatforms(entry);
            OutfitProjectData.Save();
        }

        // ---- Per-outfit row ----
        private void DrawOutfitRow(OutfitEntry entry)
        {
            if (entry.Go == null) return;
            bool isActive = IsShownActive(entry);
            bool hasBlueprintId = !string.IsNullOrWhiteSpace(entry.BlueprintId);
            bool idValid = !hasBlueprintId || IsValidBlueprintId(entry.BlueprintId);

            var rowStyle = RowStyleFor(entry, isActive);
            using (new EditorGUILayout.VerticalScope(rowStyle))
            {
                // Compact summary row. Configuration and secondary actions live behind Details.
                using (new EditorGUILayout.HorizontalScope())
                {
                    string icon = isActive ? "●" : "○";
                    entry.DetailsExpanded = EditorGUILayout.Foldout(
                        entry.DetailsExpanded, $"{icon}  {RowLabel(entry)}", true,
                        EditorStyles.foldoutHeader);
                    GUILayout.FlexibleSpace();

                    var tagColor   = isActive ? Color.green : Color.gray;
                    var oldColor   = GUI.color;
                    GUI.color      = tagColor;
                    EditorGUILayout.LabelField(isActive ? "Active" : "Stored", EditorStyles.miniLabel, GUILayout.Width(48));
                    GUI.color      = oldColor;

                    EditorGUI.BeginChangeCheck();
                    bool include = EditorGUILayout.ToggleLeft(
                        new GUIContent("Batch", "Include this outfit in batch upload"),
                        entry.IncludeInBatch, GUILayout.Width(58));
                    if (EditorGUI.EndChangeCheck()) SetIncluded(new[] { entry }, include);

                    string platforms = (entry.BuildWindows ? "Win" : "") +
                        (entry.BuildAndroid ? (entry.BuildWindows ? "/And" : "And") : "") +
                        (entry.BuildIOS ? ((entry.BuildWindows || entry.BuildAndroid) ? "/iOS" : "iOS") : "");
                    EditorGUILayout.LabelField(string.IsNullOrEmpty(platforms) ? "No platform" : platforms,
                        EditorStyles.miniLabel, GUILayout.Width(66));

                    using (new EditorGUI.DisabledScope(IsBusy))
                    {
                        if (GUILayout.Button("Select", GUILayout.Width(60)))
                            ActivateOutfit(entry);

                        if (GUILayout.Button("Ping", GUILayout.Width(44)))
                        {
                            EditorGUIUtility.PingObject(entry.Go);
                            Selection.activeGameObject = entry.Go;
                        }

                        using (new EditorGUI.DisabledScope(!hasBlueprintId || !idValid || _isExpressBusy))
                        {
                            if (GUILayout.Button("Upload", GUILayout.Width(56)))
                                AfterGui(() =>
                                {
                                    ActivateOutfit(entry);
                                    Begin(StartBatchAsync(new List<OutfitEntry> { entry }));
                                });
                        }
                    }
                }

                // Keep the most useful health summary visible even while collapsed.
                DrawContactCounter(entry);
                DrawTip("vram",
                    "▦ VRAM is the texture memory this outfit's upload would use; \"body\" is the part every " +
                    "outfit carries. The VRAM button shrinks oversized textures and asks before it changes anything.");

                if (!entry.DetailsExpanded)
                {
                    if (!hasBlueprintId)
                        DrawInlineNewOutfitButtons(entry);
                    goto EndCard;
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Blueprint ID:", GUILayout.Width(82));
                    var oldBg = GUI.backgroundColor;
                    if (!idValid) GUI.backgroundColor = new Color(1f, 0.45f, 0.45f);
                    EditorGUI.BeginChangeCheck();
                    // Delayed: Save() serializes and rewrites the ENTIRE store (every avatar,
                    // every outfit) atomically. A live field did that once per character, and
                    // the format warning fired on every half-pasted ID.
                    string typedId;
                    using (new EditorGUI.DisabledScope(IsBusy))
                        typedId = EditorGUILayout.DelayedTextField(entry.BlueprintId ?? "", GUILayout.ExpandWidth(true));
                    if (EditorGUI.EndChangeCheck()) SaveBlueprintId(entry, typedId);
                    GUI.backgroundColor = oldBg;

                    using (new EditorGUI.DisabledScope(IsBusy || _isFetchingAvatars))
                    {
                        if (GUILayout.Button(GC_PICK, GUILayout.Width(22)))
                            Begin(ShowAvatarPickerAsync(entry));
                    }
                    if (GUILayout.Button(GC_VRAM, GUILayout.Width(50)))
                        OptimizeOutfitTextures(entry);
                    using (new EditorGUI.DisabledScope(!IsValidBlueprintId(entry.BlueprintId) || _isExpressBusy))
                    {
                        if (GUILayout.Button(GC_THUMB, GUILayout.Width(52)))
                            StartThumbnailUpdate(entry);
                    }
                }

                if (!idValid)
                    EditorGUILayout.HelpBox(
                        "This doesn't look like a valid Blueprint ID (expected: avtr_ followed by a GUID). " +
                        "Uploading with a wrong ID can overwrite a different avatar!", MessageType.Warning);

                // New outfit (no Blueprint ID yet) → inline first-time setup buttons
                if (!hasBlueprintId)
                    DrawInlineNewOutfitButtons(entry);

                // Variants build for their base's platforms (see OutfitVariants.cs).
                if (!entry.IsVariant)
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Build platforms", EditorStyles.miniLabel, GUILayout.Width(96));

                    EditorGUI.BeginChangeCheck();
                    entry.BuildWindows = EditorGUILayout.ToggleLeft("Win", entry.BuildWindows, GUILayout.Width(45));
                    entry.BuildAndroid = EditorGUILayout.ToggleLeft("And", entry.BuildAndroid, GUILayout.Width(45));
                    entry.BuildIOS     = EditorGUILayout.ToggleLeft("iOS", entry.BuildIOS, GUILayout.Width(40));
                    if (EditorGUI.EndChangeCheck()) SavePlatforms(entry);
                }

                // Last-upload info (per platform)
                if (hasBlueprintId && entry.Data != null)
                {
                    string last = $"Last upload — Win: {AgoLabel(entry.Data.lastUploadWindows)}";
                    if (entry.BuildAndroid || !string.IsNullOrEmpty(entry.Data.lastUploadAndroid))
                        last += $" · And: {AgoLabel(entry.Data.lastUploadAndroid)}";
                    if (entry.BuildIOS || !string.IsNullOrEmpty(entry.Data.lastUploadIOS))
                        last += $" · iOS: {AgoLabel(entry.Data.lastUploadIOS)}";
                    EditorGUILayout.LabelField(last, EditorStyles.miniLabel);
                }

                // Row 4: blendshape foldout — a variant uses its base's
                if (!entry.IsVariant) DrawBlendShapeFoldout(entry);

                // Per-outfit item (accessory) selection + FaceEmo (FaceEmo, too, comes from the base)
                DrawOutfitItems(entry);
                if (!entry.IsVariant) DrawOutfitFaceEmo(entry);

                if (entry.IsVariant) DrawVariantFooter(entry);
                else                 DrawAddVariantRow(entry);

            EndCard:;
            }
            if (_ghostCapture && Event.current.type == EventType.Repaint)
                _ghostRows.Add(new GhostRow
                {
                    rect   = GUILayoutUtility.GetLastRect(),
                    name   = entry.Name,
                    active = isActive
                });
            EditorGUILayout.Space(2);
        }

        // ---- Blendshape foldout ----
        private void DrawBlendShapeFoldout(OutfitEntry entry)
        {
            int configuredCount = entry.BlendShapes.Count;
            string foldoutLabel = configuredCount > 0
                ? $"Blendshapes  ({configuredCount} overrides)"
                : "Blendshapes";

            entry.BlendShapeExpanded = EditorGUILayout.Foldout(
                entry.BlendShapeExpanded, foldoutLabel, true, EditorStyles.foldout);

            if (!entry.BlendShapeExpanded) return;

            if (_skinRenderer == null || _skinRenderer.sharedMesh == null)
            {
                EditorGUILayout.HelpBox(
                    "No skin mesh selected. Pick a SkinnedMeshRenderer in the 'Avatar skin' field above.",
                    MessageType.Info);
                return;
            }

            var mesh    = _skinRenderer.sharedMesh;
            int bsCount = mesh.blendShapeCount;

            // Search bar
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Search:", GUILayout.Width(58));
                entry.BlendShapeSearch = EditorGUILayout.TextField(entry.BlendShapeSearch ?? "");
                if (GUILayout.Button("✕", EditorStyles.miniButton, GUILayout.Width(22)))
                {
                    entry.BlendShapeSearch = "";
                    GUI.FocusControl(null);
                }
            }

            // "Capture" convenience button
            if (GUILayout.Button("Capture current skin values as overrides", EditorStyles.miniButton))
            {
                for (int i = 0; i < bsCount; i++)
                {
                    float w = _skinRenderer.GetBlendShapeWeight(i);
                    if (w > 0f)
                        entry.BlendShapes[mesh.GetBlendShapeName(i)] = w;
                }
                SaveBlendShapes(entry);
                Repaint();
            }

            EditorGUILayout.Space(2);

            string filter = (entry.BlendShapeSearch ?? "").ToLower();
            bool   dirty  = false;

            // Scrollable list so long blendshape lists don't overflow the window
            entry.BlendShapeScroll = EditorGUILayout.BeginScrollView(
                entry.BlendShapeScroll, GUILayout.Height(Mathf.Min(260f, Mathf.Max(1, bsCount) * 20f + 4f)));

            for (int i = 0; i < bsCount; i++)
            {
                string bsName = mesh.GetBlendShapeName(i);

                if (!string.IsNullOrEmpty(filter) && !bsName.ToLower().Contains(filter))
                    continue;

                bool  isPinned   = entry.BlendShapes.TryGetValue(bsName, out float storedVal);
                float displayVal = isPinned ? storedVal : _skinRenderer.GetBlendShapeWeight(i);

                // Draw toggle + slider on the same row without IndentLevelScope
                // (IndentLevelScope shifts visuals but not click rects, causing misses)
                Rect rowRect = EditorGUILayout.GetControlRect(false, 18f);

                // Checkbox — 20px on the left
                Rect toggleRect = new Rect(rowRect.x, rowRect.y, 20f, rowRect.height);
                bool nowPinned  = GUI.Toggle(toggleRect, isPinned, GUIContent.none);
                if (nowPinned != isPinned)
                {
                    if (nowPinned) entry.BlendShapes[bsName] = displayVal;
                    else           entry.BlendShapes.Remove(bsName);
                    dirty = true;
                }

                // Slider fills the rest of the row
                Rect sliderRect = new Rect(rowRect.x + 22f, rowRect.y, rowRect.width - 22f, rowRect.height);
                using (new EditorGUI.DisabledScope(!nowPinned))
                {
                    float newVal = GUI.HorizontalSlider(
                        new Rect(sliderRect.x + sliderRect.width - 120f, sliderRect.y + 2f, 100f, sliderRect.height - 4f),
                        displayVal, 0f, 100f);

                    // Label with name + value
                    GUI.Label(new Rect(sliderRect.x, sliderRect.y, sliderRect.width - 124f, sliderRect.height),
                        bsName, EditorStyles.label);
                    GUI.Label(new Rect(sliderRect.x + sliderRect.width - 18f, sliderRect.y, 18f, sliderRect.height),
                        Mathf.RoundToInt(displayVal).ToString(), EditorStyles.miniLabel);

                    if (nowPinned && Math.Abs(newVal - displayVal) > 0.001f)
                    {
                        entry.BlendShapes[bsName] = newVal;
                        dirty = true;
                    }
                }
            }
            EditorGUILayout.EndScrollView();
            RegisterNestedScrollRect();

            if (dirty) { SaveBlendShapes(entry); Repaint(); }

            // Clear all button
            if (configuredCount > 0)
            {
                EditorGUILayout.Space(2);
                if (GUILayout.Button("Clear all overrides", EditorStyles.miniButton))
                {
                    entry.BlendShapes.Clear();
                    SaveBlendShapes(entry);
                    Repaint();
                }
            }
        }

        // ---- Batch section ----
        private void DrawBatchSection()
        {
            int included  = _outfits.Count(o => o.IncludeInBatch);
            int ready     = _outfits.Count(o => o.IncludeInBatch && !string.IsNullOrWhiteSpace(o.BlueprintId));
            int needSetup = included - ready;

            DrawTip("batch",
                "Ticked outfits upload one after another. If Unity switches platform or recompiles in " +
                "between, the queue picks up where it left off. If you leave it alone, tick \"Go on after errors\".");
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Batch Upload", EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(IsBusy))
                {
                    if (GUILayout.Button(GC_DRYRUN, EditorStyles.miniButton, GUILayout.Width(60)))
                        RunDryRun();
                }
                if (GUILayout.Button(GC_LOG, EditorStyles.miniButton, GUILayout.Width(36)))
                    OpenUploadLog();
            }
            EditorGUILayout.LabelField(
                needSetup > 0
                    ? $"{included} selected — {ready} ready, {needSetup} need setup (you'll be asked to Express / configure them first)"
                    : $"{ready} outfit(s) ready  (have a Blueprint ID + \"Include in batch\" checked)",
                EditorStyles.miniLabel);

            // Never locked: the second one can also be ticked while a batch runs.
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                _soundEnabled    = EditorGUILayout.ToggleLeft("🔔 Sound when done", _soundEnabled, GUILayout.Width(140));
                _goOnAfterErrors = EditorGUILayout.ToggleLeft(GC_GO_ON, _goOnAfterErrors, GUILayout.Width(150));
                if (EditorGUI.EndChangeCheck())
                {
                    EditorPrefs.SetBool(PREFS_SOUND_ENABLED, _soundEnabled);
                    EditorPrefs.SetBool(PREFS_GO_ON, _goOnAfterErrors);
                }
            }
            EditorGUILayout.Space(4);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (!IsBatchRunning)
                {
                    using (new EditorGUI.DisabledScope(included == 0 || IsBusy))
                    {
                        Color oldColor = GUI.backgroundColor;
                        if (_run != null && _run.AllConfirmed) GUI.backgroundColor = new Color(0.2f, 0.8f, 0.2f);

                        string btnLabel = needSetup > 0
                            ? $"Upload All ({included})  —  {needSetup} need setup"
                            : $"Batch Upload All ({ready})";
                        if (GUILayout.Button(btnLabel, GUILayout.Height(30)))
                        {
                            var includedAll = _outfits.Where(o => o.IncludeInBatch).ToList();
                            AfterGui(() => Begin(StartBatchWithSetupAsync(includedAll)));
                        }

                        GUI.backgroundColor = oldColor;
                    }
                }
                else
                {
                    Rect r = EditorGUILayout.GetControlRect(GUILayout.Height(30), GUILayout.ExpandWidth(true));

                    // Tinted by the platform of the upload at hand
                    var platform = _run.InProgress?.platform ?? GetCurrentPlatform();
                    Color oldColor = GUI.color;
                    if (platform == UploadPlatform.Android) GUI.color = new Color(0.65f, 1.0f, 0.65f);  // Brighter Green
                    if (platform == UploadPlatform.iOS)     GUI.color = new Color(0.8f, 0.85f, 0.9f);   // Light Silver-Blue
                    if (platform == UploadPlatform.Windows) GUI.color = new Color(0.65f, 0.85f, 1.0f);  // Brighter Blue

                    EditorGUI.ProgressBar(r, RunProgress(),
                        $"Uploading {_run.CurrentNumber} / {_run.Total} ({platform})…");
                    GUI.color      = oldColor;

                    if (GUILayout.Button("Cancel", GUILayout.Width(66), GUILayout.Height(30)))
                        AfterGui(CancelRun);
                }
            }

            if (_run != null && !_run.active) DrawLastRunActions();

            if (!string.IsNullOrEmpty(_statusMessage))
            {
                EditorGUILayout.Space(2);
                EditorGUILayout.HelpBox(_statusMessage, _statusType);
            }
            bool questionInPanel = IsBatchRunning && _run.InProgress?.stage == UploadStage.Confirming && SdkCompat.RightsQuestionIsOpen();
            if (questionInPanel)
                EditorGUILayout.HelpBox("The VRChat SDK is waiting for your answer in its own panel.", MessageType.Warning);
            if ((_needsSignIn || questionInPanel) && GUILayout.Button("Open the VRChat SDK panel", GUILayout.Height(24)))
                AfterGui(SdkCompat.OpenPanel);
        }

        /// <summary>What can be done about the uploads of the last run that did not go through.</summary>
        private void DrawLastRunActions()
        {
            var failed  = _run.Retryable;
            var unclear = _run.items.Where(i => i.outcome == UploadOutcome.Unclear).ToList();
            if (failed.Count + unclear.Count == 0) return;

            EditorGUILayout.Space(2);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(IsBusy))
                {
                    Color oldColor = GUI.backgroundColor;
                    GUI.backgroundColor = new Color(0.95f, 0.75f, 0.3f);
                    if (failed.Count > 0 && GUILayout.Button($"↻ Retry failed ({failed.Count})", GUILayout.Height(24)))
                        AfterGui(() => Begin(UploadAgainAsync(failed)));
                    GUI.backgroundColor = oldColor;

                    // Not part of "Retry failed": these may have arrived.
                    if (unclear.Count > 0 && GUILayout.Button($"Not confirmed ({unclear.Count})…", GUILayout.Height(24)))
                        AfterGui(() =>
                        {
                            if (EditorUtility.DisplayDialog("Upload again?",
                                    "VRChat did not confirm these uploads, but they may have arrived:\n\n• " +
                                    string.Join("\n• ", unclear.Select(i => $"{i.outfit} ({i.platform})")) +
                                    "\n\nLook at the avatars on VRChat first. Upload them again?", "Upload again", "Cancel"))
                                Begin(UploadAgainAsync(unclear));
                        });
                }
                if (GUILayout.Button("Dismiss", GUILayout.Width(70), GUILayout.Height(24)))
                    AfterGui(() => { _run = null; SaveRun(); });
            }
        }

        // ============================================================
        //  Core logic
        // ============================================================

        /// <summary>Switches the scene to an outfit and says so.</summary>
        public void ActivateOutfit(OutfitEntry target)
        {
            if (_outfitsParent == null) return;
            string removedId = SwitchSceneTo(target);
            if (removedId == null) SetStatus($"✓ Activated: {target.Name}", MessageType.Info);
            else                   ReportRemovedBlueprintId(target, removedId);
            Repaint();
        }

        /// <summary>Sets the chosen outfit to Untagged and all others to EditorOnly, and gives the avatar the
        /// outfit's Blueprint ID, blendshapes, items and FaceEmo. Returns the ID that was taken off the avatar
        /// because the outfit has none yet, otherwise null.</summary>
        private string SwitchSceneTo(OutfitEntry target)
        {
            _ownChanges = 3;   // Unity reports them a moment later; they are no edits by the person

            Undo.SetCurrentGroupName($"Activate Outfit: {target.Name}");
            int group = Undo.GetCurrentGroup();

            foreach (var entry in _outfits)
            {
                if (entry.Go == null) continue;

                // Compare objects, not entries: a variant and its base share one outfit object,
                // and comparing entries let whichever came last in the list switch it off again.
                bool   wantActive = (entry.Go == target.Go);
                string wantTag    = wantActive ? "Untagged" : "EditorOnly";

                bool tagNeedsChange    = entry.Go.tag       != wantTag;
                bool activeNeedsChange = entry.Go.activeSelf != wantActive;

                // Only touch (and record undo for) objects that actually need changing
                if (!tagNeedsChange && !activeNeedsChange) continue;

                Undo.RecordObject(entry.Go, "Set outfit active/tag");

                if (tagNeedsChange)    entry.Go.tag = wantTag;
                if (activeNeedsChange) entry.Go.SetActive(wantActive);

                EditorUtility.SetDirty(entry.Go);
            }

            string removedId = SetAvatarId(target.BlueprintId);

            // Reset every blendshape managed by any outfit before applying the target's values.
            // Otherwise an override from the previously active outfit leaks into this one.
            if (_skinRenderer != null && _skinRenderer.sharedMesh != null)
            {
                Undo.RecordObject(_skinRenderer, "Set blendshapes for outfit");
                var mesh = _skinRenderer.sharedMesh;
                var managed = new HashSet<string>(_outfits
                    .Where(o => o != null)
                    .SelectMany(o => o.BlendShapes.Keys));
                foreach (string name in managed)
                {
                    int idx = mesh.GetBlendShapeIndex(name);
                    if (idx >= 0) _skinRenderer.SetBlendShapeWeight(idx, 0f);
                }
                foreach (var kv in target.BlendShapes)
                {
                    int idx = mesh.GetBlendShapeIndex(kv.Key);
                    if (idx >= 0)
                        _skinRenderer.SetBlendShapeWeight(idx, kv.Value);
                }
                EditorUtility.SetDirty(_skinRenderer);
            }

            _activatedName = target.Name;

            // Apply item (accessory) include/exclude tags for THIS outfit's selection
            ApplyItemStates(target);

            // Apply this outfit's FaceEmo (active → Untagged, other outfits' FaceEmo → EditorOnly)
            ApplyFaceEmoStates(target);

            Undo.CollapseUndoOperations(group);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            return removedId;
        }

        /// <summary>Keeps the PipelineManager's blueprintId in step with the active entry: its ID, or
        /// none while it has none yet. Only setting it when the target had one left the
        /// PREVIOUS outfit's ID on the avatar — an upload from the VRChat SDK window then
        /// overwrote that other avatar with this outfit (easy to hit with a fresh variant).
        /// Returns the ID that was taken off without another one taking its place, otherwise null.</summary>
        private string SetAvatarId(string id)
        {
            _ownChanges = 3;
            var pm = AvatarPipeline();
            if (pm == null) return null;
            string wantId = (id ?? "").Trim();
            string hasId  = pm.blueprintId ?? "";
            if (hasId == wantId) return null;

            Undo.RecordObject(pm, "Set Blueprint ID");
            pm.blueprintId = wantId;
            EditorUtility.SetDirty(pm);
            return wantId.Length == 0 && !string.IsNullOrWhiteSpace(hasId) ? hasId : null;
        }

        /// <summary>The entry just activated has no Blueprint ID, so the one on the avatar was
        /// taken off. Say so — and if no outfit here uses that ID, it existed only on the avatar
        /// (uploaded before this tool was used, say), so put it in the Console instead of
        /// letting it disappear without a trace.</summary>
        private void ReportRemovedBlueprintId(OutfitEntry target, string removedId)
        {
            bool usedByAnOutfit = _outfits.Any(o => o != null &&
                string.Equals((o.BlueprintId ?? "").Trim(), removedId.Trim(), StringComparison.OrdinalIgnoreCase));
            if (usedByAnOutfit)
            {
                SetStatus($"✓ Activated: {target.Name} — it has no Blueprint ID yet, so the avatar's ID was cleared.",
                    MessageType.Info);
                return;
            }

            Debug.Log($"[OutfitBatchUploader] Took Blueprint ID {removedId} off the avatar: \"{target.Name}\" has none " +
                      "yet, and leaving it there would let an upload from the VRChat SDK window overwrite that avatar " +
                      "with this outfit. No outfit in this tool uses that ID — if it belongs to one, paste it into that " +
                      "outfit's Blueprint ID field. Ctrl+Z undoes the Select and puts it back.");
            SetStatus($"✓ Activated: {target.Name} — it has no Blueprint ID yet, so {removedId} was taken off the avatar. " +
                      "No outfit here uses that ID; it is in the Console if you need it (Ctrl+Z puts it back).",
                MessageType.Info);
            Notify(_texts.IdTakenOff(target.Name, removedId), Tone.Warning);
        }

        // ---- Blendshape persistence ----

        private static void SaveBlendShapes(OutfitEntry entry)
        {
            if (entry.Data == null) return;
            entry.Data.blendShapes.Clear();
            foreach (var kv in entry.BlendShapes)
                entry.Data.blendShapes.Add(new OutfitProjectData.BlendShapeOverride { name = kv.Key, value = kv.Value });
            OutfitProjectData.Save();
        }

        private static void LoadBlendShapes(OutfitEntry entry)
        {
            entry.BlendShapes.Clear();
            if (entry.Data == null) return;
            foreach (var bs in entry.Data.blendShapes)
                if (!string.IsNullOrEmpty(bs.name))
                    entry.BlendShapes[bs.name] = bs.value;
        }

        // ---- Confirm sound ----
        /// <summary>Finds the confirm AudioClip even if the tool folder was renamed:
        /// tries the historical hard-coded path first, then searches the whole project by name.</summary>
        private static AudioClip LoadConfirmClip()
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(SOUND_ASSET_PATH);
            if (clip != null) return clip;

            foreach (var guid in AssetDatabase.FindAssets("UI Confirm Sound t:AudioClip"))
            {
                var found = AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid));
                if (found != null) return found;
            }
            return null;
        }

        private void PlayConfirmSound()
        {
            if (!_soundEnabled) return;

            var clip = LoadConfirmClip();
            if (clip == null)
            {
                Debug.LogWarning("[OutfitBatchUploader] Could not find the confirm sound 'UI Confirm Sound' anywhere in the project.");
                return;
            }

            // Unity's AudioUtil is internal — reached through the SdkCompat reflection layer.
            SdkCompat.PlayPreviewClip(clip);
        }

        // ============================================================
        //  Helpers
        // ============================================================
        /// <summary>Runs an action after the current GUI pass. Things like registering a new parent object
        /// change which controls get drawn, and doing that between Unity's Layout and Repaint passes throws
        /// layout errors.</summary>
        private void AfterGui(Action action)
        {
            EditorApplication.delayCall += () =>
            {
                if (this == null) return;   // window closed in between
                action();
                Repaint();
            };
        }

        /// <summary>Starts work without waiting for it. Its errors end up in the Console instead of getting lost.</summary>
        private static async void Begin(Task work)
        {
            try { await work; }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        /// <summary>Unity calls this ten times a second while the window can be seen.</summary>
        private void OnInspectorUpdate()
        {
            // The SDK asks its question in another window, so nothing here would notice.
            if (IsBatchRunning && _run.InProgress?.stage == UploadStage.Confirming) Repaint();
            if (_studioOpen) UpdateStudio();
        }

        /// <summary>Everything here calls Repaint when something changed. The new view does not draw itself on
        /// a repaint, it has to be told.</summary>
        private new void Repaint()
        {
            _studioStale = true;
            base.Repaint();
        }

        // ============================================================
        //  Smooth / momentum scrolling for the main outfit list.
        //  IMGUI windows repaint event-driven (not at monitor refresh
        //  rate) — during the glide an update tick drives repaints, so
        //  the animation runs at full editor frame rate. Flick the
        //  wheel and the list keeps gliding with friction after release.
        //  Wheel events over nested lists (blendshapes/items) are left
        //  to those lists.
        // ============================================================
        private float  _scrollVelocity;
        private bool   _scrollAnimActive;
        private double _lastScrollAnimTime;
        private float  _lastAnimScrollY = -1f;
        private Rect   _mainListScreenRect;
        private readonly List<Rect> _nestedScrollScreenRects = new List<Rect>();

        // ---- Motion blur (cosmetic ghost trails while the list glides) ----
        private const string PREFS_MOTION_BLUR = "ShiroOutfitUploader_MotionBlur";
        private bool _motionBlur;
        private bool _ghostCapture;

        private struct GhostRow
        {
            public Rect rect;
            public string name;
            public bool active;
        }
        private readonly List<GhostRow> _ghostRows = new List<GhostRow>();

        /// <summary>Draws translucent, velocity-offset copies of the row silhouettes —
        /// poor man's motion blur. Non-layout GUI calls, Repaint event only, so IMGUI
        /// control IDs stay untouched. Runs only while the glide is fast enough.</summary>
        private void DrawScrollGhosts()
        {
            if (!_motionBlur || !_scrollAnimActive) return;
            if (Event.current.type != EventType.Repaint) return;

            float speed = Mathf.Abs(_scrollVelocity);
            if (speed < 6f) return;

            float strength = Mathf.InverseLerp(6f, 55f, Mathf.Clamp(speed, 0f, 55f));
            Color old = GUI.color;
            for (int g = 1; g <= 2; g++)
            {
                GUI.color = new Color(1f, 1f, 1f, (0.22f / g) * strength);
                float off = _scrollVelocity * 0.6f * g;   // trail behind the motion
                for (int i = 0; i < _ghostRows.Count; i++)
                {
                    var gr = _ghostRows[i];
                    var r = new Rect(gr.rect.x, gr.rect.y + off, gr.rect.width, gr.rect.height);
                    GUI.Box(r, GUIContent.none, gr.active ? _activeRowStyle : _inactiveRowStyle);
                    GUI.Label(new Rect(r.x + 6f, r.y + 4f, r.width - 12f, 18f),
                        (gr.active ? "●  " : "○  ") + gr.name, EditorStyles.boldLabel);
                }
            }
            GUI.color = old;
        }

        /// <summary>Call right after a nested EndScrollView so wheel events over it stay native.</summary>
        private void RegisterNestedScrollRect()
        {
            if (Event.current.type == EventType.Repaint)
                _nestedScrollScreenRects.Add(GUIUtility.GUIToScreenRect(GUILayoutUtility.GetLastRect()));
        }

        private void HandleSmoothScrollEvent()
        {
            var e = Event.current;
            if (e.type != EventType.ScrollWheel) return;

            Vector2 sp = GUIUtility.GUIToScreenPoint(e.mousePosition);
            if (!_mainListScreenRect.Contains(sp)) return;
            for (int i = 0; i < _nestedScrollScreenRects.Count; i++)
                if (_nestedScrollScreenRects[i].Contains(sp)) return;

            _scrollVelocity += e.delta.y * 4.5f;                       // flick impulse
            _scrollVelocity  = Mathf.Clamp(_scrollVelocity, -90f, 90f);
            StartScrollAnim();
            e.Use();
        }

        private void StartScrollAnim()
        {
            _lastScrollAnimTime = EditorApplication.timeSinceStartup;
            _lastAnimScrollY = -1f;
            if (_scrollAnimActive) return;
            _scrollAnimActive = true;
            EditorApplication.update += ScrollAnimTick;
        }

        private void StopScrollAnim()
        {
            _scrollAnimActive = false;
            _scrollVelocity = 0f;
            EditorApplication.update -= ScrollAnimTick;
        }

        private void ScrollAnimTick()
        {
            double now = EditorApplication.timeSinceStartup;
            float dt = Mathf.Clamp((float)(now - _lastScrollAnimTime), 0.001f, 0.05f);
            _lastScrollAnimTime = now;

            float startY = _scroll.y;
            // Position didn't move since last tick although we pushed → list hit its end.
            if (Mathf.Approximately(startY, _lastAnimScrollY)) { StopScrollAnim(); Repaint(); return; }
            _lastAnimScrollY = startY;

            _scroll.y += _scrollVelocity * (dt * 60f);
            _scrollVelocity *= Mathf.Exp(-5f * dt);                    // friction / glide decay

            if (_scroll.y <= 0f) { _scroll.y = 0f; StopScrollAnim(); }
            else if (Mathf.Abs(_scrollVelocity) < 0.4f) StopScrollAnim();

            Repaint();
        }

        private static bool TryReadStamp(string stamp, out DateTime time) =>
            DateTime.TryParseExact(stamp, "yyyy-MM-dd HH:mm",
                System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out time);

        /// <summary>"3d ago" style label for a stored "yyyy-MM-dd HH:mm" timestamp.</summary>
        private static string AgoLabel(string stamp)
        {
            if (string.IsNullOrEmpty(stamp)) return "never";
            if (!TryReadStamp(stamp, out var dt)) return "?";
            var span = DateTime.Now - dt;
            if (span.TotalMinutes < 1)  return "just now";
            if (span.TotalMinutes < 60) return $"{(int)span.TotalMinutes}m ago";
            if (span.TotalHours  < 24)  return $"{(int)span.TotalHours}h ago";
            return $"{(int)span.TotalDays}d ago";
        }

#if UNITY_EDITOR_WIN
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct FLASHWINFO
        {
            public uint cbSize;
            public IntPtr hwnd;
            public uint dwFlags;
            public uint uCount;
            public uint dwTimeout;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool FlashWindowEx(ref FLASHWINFO pwfi);
#endif

        /// <summary>Flashes the Unity taskbar icon until the window gets focus —
        /// so long batches get noticed even when you're AFK / in another app.</summary>
        private static void FlashTaskbar()
        {
#if UNITY_EDITOR_WIN
            try
            {
                IntPtr h = System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle;
                if (h == IntPtr.Zero) return;
                var fi = new FLASHWINFO
                {
                    cbSize    = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(FLASHWINFO)),
                    hwnd      = h,
                    dwFlags   = 3u | 12u,   // FLASHW_ALL | FLASHW_TIMERNOFG
                    uCount    = 0,
                    dwTimeout = 0
                };
                FlashWindowEx(ref fi);
            }
            catch { /* purely cosmetic */ }
#endif
        }

        /// <param name="alsoInStudio">False for what the new view shows in its own way.</param>
        private void SetStatus(string msg, MessageType type, bool alsoInStudio = true)
        {
            _statusMessage = msg;
            _statusType    = type;
            if (alsoInStudio && (type == MessageType.Error || type == MessageType.Warning))
                Notify(msg, type == MessageType.Error ? Tone.Error : Tone.Warning);
        }

        private static void DrawSeparator()
        {
            EditorGUILayout.LabelField("", GUI.skin.horizontalSlider);
        }

        private void InitStyles()
        {
            if (_stylesInited) return;
            _stylesInited = true;

            _headerStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize  = 15,
                alignment = TextAnchor.MiddleLeft
            };

            _activeRowTex = MakeTex(2, 2, new Color(0.15f, 0.45f, 0.15f, 0.35f));
            _activeRowStyle = new GUIStyle(EditorStyles.helpBox)
            {
                padding = new RectOffset(6, 6, 4, 4),
                margin  = new RectOffset(0, 0, 0, 0),
                normal  = { background = _activeRowTex }
            };

            _inactiveRowStyle = new GUIStyle(EditorStyles.helpBox)
            {
                padding = new RectOffset(6, 6, 4, 4),
                margin  = new RectOffset(0, 0, 0, 0)
            };
        }

        private static Texture2D MakeTex(int w, int h, Color col)
        {
            var pix = new Color[w * h];
            for (int i = 0; i < pix.Length; i++) pix[i] = col;
            // HideAndDontSave keeps it out of the scene and asset save paths; DisposeStyles()
            // owns it from here on.
            var t = new Texture2D(w, h) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels(pix);
            t.Apply();
            return t;
        }

        /// <summary>Releases the generated row background and forces the styles to be rebuilt on
        /// the next OnGUI. Without this every domain reload and every dock/undock left another
        /// orphaned Texture2D behind — the source of Unity's "Cleaning up leaked objects" notices.
        /// Styles and texture are dropped together so a style can never point at a destroyed one.</summary>
        private void DisposeStyles()
        {
            if (_activeRowTex != null) DestroyImmediate(_activeRowTex);
            _activeRowTex     = null;
            _activeRowStyle   = null;
            _inactiveRowStyle = null;
            // Copies of the row styles — they point at the texture destroyed above.
            _activeVariantRowStyle   = null;
            _inactiveVariantRowStyle = null;
            _headerStyle      = null;
            _stylesInited     = false;
        }

        // ============================================================
        //  Data
        // ============================================================
        [Serializable]
        public class OutfitEntry
        {
            public GameObject                  Go;
            public string                      Name;
            // Variants share Go with their base outfit. BaseName is that outfit's name
            // (null for a normal outfit); settings the variant inherits are keyed by it.
            public string                      BaseName;
            public string                      VariantName;
            public bool                        IsVariant    => !string.IsNullOrEmpty(VariantName);
            public string                      SettingsName => BaseName ?? Name;
            public string                      BlueprintId      = "";
            public bool                        IncludeInBatch   = true;
            public bool                        BuildWindows     = true;
            public bool                        BuildAndroid     = false;
            public bool                        BuildIOS         = false;
            internal OutfitProjectData.OutfitData Data;   // project-local persistent record
            // Blendshape overrides: name → value (0-100). Only entries present here are applied.
            public Dictionary<string, float>   BlendShapes      = new Dictionary<string, float>();
            public bool                        DetailsExpanded  = false;
            public bool                        BlendShapeExpanded = false;
            public string                      BlendShapeSearch   = "";
            public Vector2                     BlendShapeScroll;
        }

    }
}
