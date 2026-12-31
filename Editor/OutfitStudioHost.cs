// ============================================================
//  VRC Outfit Batch Uploader — the new view in this window
//  (partial class — lives alongside OutfitBatchUploader.cs)
//
//  The views in Editor/Studio only draw a StudioState and pass on
//  what the person wants. This file is their other side: it
//  describes the window's data as a StudioState and carries the
//  wishes out with the same functions the classic view uses. There
//  is one list of outfits, one run and one store for both views.
//
//  Prototype: uploads are played through by SimulatedUploadBackend.
//  Nothing in here can start a real one.
// ============================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;   // TextureCreationFlags
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;

namespace ShiroTools
{
    public partial class OutfitBatchUploader : IStudioActions
    {
        private const string PREFS_LANGUAGE = "ShiroOutfitUploader_Language";       // a UiLanguage
        private const string PREFS_STILL    = "ShiroOutfitUploader_ReduceMotion";

        [SerializeField] private bool _studioOpen;
        [SerializeField] private StudioUi _studioUi = new StudioUi();
        [NonSerialized] private StudioView _studio;
        [NonSerialized] private bool _studioStale;        // something changed since the view was last drawn
        [NonSerialized] private bool _studioDark;         // the skin it was last drawn for
        [NonSerialized] private bool _hierarchyChanged;
        [NonSerialized] private Texts _texts = Texts.English;
        [NonSerialized] private bool _reduceMotion;
        [NonSerialized] private string _notice = "";
        [NonSerialized] private Tone _noticeTone;
        [NonSerialized] private CancellationTokenSource _simulation;

        // ============================================================
        //  Opening and closing
        // ============================================================
        private void LoadStudioPrefs()
        {
            var ownLanguage = Application.systemLanguage == SystemLanguage.German ? UiLanguage.German : UiLanguage.English;
            _texts = Texts.For((UiLanguage)EditorPrefs.GetInt(PREFS_LANGUAGE, (int)ownLanguage));
            _reduceMotion = EditorPrefs.GetBool(PREFS_STILL, SystemReducesMotion());
        }

        /// <summary>Unity calls this once the window can show interface elements, also after a script reload.</summary>
        private void CreateGUI() => BuildStudio();

        private void EnterStudio()
        {
            _studioOpen = true;
            _checks.Clear();            // nobody watched for edits until now
            _hierarchyChanged = true;   // and the classic view does not follow the scene by itself
            BuildStudio();
        }

        private void BuildStudio()
        {
            if (!_studioOpen || _studio != null) return;

            // Not Path.GetDirectoryName: on Windows it returns "\", and AssetDatabase only knows "/".
            string script = AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(this));
            var style = AssetDatabase.LoadAssetAtPath<StyleSheet>(script.Substring(0, script.LastIndexOf('/') + 1) + "Studio/Studio.uss");
            if (style == null)
            {
                LeaveStudio();
                SetStatus(_texts.StyleMissing, MessageType.Error);
                return;
            }

            try
            {
                _studio = new StudioView(this, _studioUi, _texts);
                _studio.styleSheets.Add(style);
                rootVisualElement.Add(_studio);
                WatchForEdits(true);
                RefreshStudio();
            }
            catch (Exception ex)
            {
                // Better the classic view than an empty window without a way back.
                Debug.LogException(ex);
                LeaveStudio();
                SetStatus(_texts.ViewFailed, MessageType.Error);
            }
        }

        /// <summary>Back to the classic view. Whatever only exists for the new one ends here.</summary>
        private void LeaveStudio()
        {
            if (_run != null && _run.simulated)
            {
                _simulation?.Cancel();
                _run = null;
                SaveRun();
            }
            _checksWanted?.Cancel();
            WatchForEdits(false);
            DropPictures();
            _notice = "";
            _studio?.RemoveFromHierarchy();
            _studio = null;
            _studioOpen = false;
            Repaint();
        }

        /// <summary>Another avatar: what was typed, selected and checked belonged to the previous one.</summary>
        private void ResetStudioForAvatar()
        {
            _checks.Clear();
            _ownResults.Clear();
            _studioUi.selected = "";
            _studioUi.search = "";
            _studioUi.detailOpen = _studioUi.queueOpen = _studioUi.reviewing = _studioUi.adding = false;
            _studioUi.outfitsScroll = _studioUi.newScroll = _studioUi.detailScroll = 0;
            _studioUi.drafts.Clear();
            _notice = "";
        }

        // ============================================================
        //  Keeping it up to date
        // ============================================================
        /// <summary>Ten times a second while the window can be seen. Draws only when something changed.</summary>
        private void UpdateStudio()
        {
            BuildStudio();   // normally CreateGUI has done it
            if (_studio == null) return;

            if (_hierarchyChanged && !IsBusy)
            {
                _hierarchyChanged = false;
                FollowHierarchy();
            }
            RecheckAfterEdits();
            LoadPictures();
            if (_studioDark != EditorGUIUtility.isProSkin) _studioStale = true;

            if (_studioStale) RefreshStudio();
            else if (IsBatchRunning) _studio.RefreshProgress(SendProgress);
        }

        private void RefreshStudio()
        {
            if (_studio == null) return;
            _studioStale = false;   // first: an error below must not repeat ten times a second
            _studioDark = EditorGUIUtility.isProSkin;
            RunOwnChecks();
            _studio.Refresh(DescribeStudio());
        }

        /// <summary>The view promises that a new outfit shows up at once, so here the list follows the scene.</summary>
        private void FollowHierarchy()
        {
            var avatars = FindObjectsOfType<VRCAvatarDescriptor>().Select(d => d.gameObject).ToList();
            if (_avatarRoot == null || !new HashSet<GameObject>(avatars).SetEquals(_avatarsInScene)) ScanScene();
            else if (!ListMatchesScene()) RebuildOutfitList();
            NoticeOtherParts();
            Repaint();
        }

        private bool ListMatchesScene()
        {
            if (_outfitsParent == null) return FindDeepChild(_avatarRoot.transform, _outfitsParentName) == null;
            var folder = _outfitsParent.transform;
            if (folder.name != _outfitsParentName || !folder.IsChildOf(_avatarRoot.transform)) return false;

            var listed = _outfits.Where(o => !o.IsVariant).ToList();
            if (listed.Count != folder.childCount) return false;
            for (int i = 0; i < listed.Count; i++)
                if (listed[i].Go != folder.GetChild(i).gameObject || listed[i].Name != listed[i].Go.name) return false;
            return true;
        }

        // ============================================================
        //  What the view shows
        // ============================================================
        private float SendProgress => _run?.InProgress?.stage == UploadStage.Uploading ? _sendProgress : -1;

        private OutfitEntry Entry(string outfit) => _outfits.FirstOrDefault(o => o != null && o.Go != null && o.Name == outfit);

        private StudioState DescribeStudio()
        {
            EnsureItemsBuilt();
            var platform = GetCurrentPlatform();
            return new StudioState
            {
                Texts           = _texts,
                Dark            = _studioDark,
                ReduceMotion    = _reduceMotion,
                Avatars         = _avatarsInScene.Where(a => a != null).Select(a => (a.GetInstanceID(), a.name)).ToList(),
                AvatarId        = _avatarRoot != null ? _avatarRoot.GetInstanceID() : 0,
                Avatar          = _avatarRoot != null ? _avatarRoot.name : "",
                FolderName      = _outfitsParentName,
                ItemsFolderName = ItemsParentNameForSetup(),
                HasFolder       = _outfitsParent != null,
                Platform        = platform,
                Outfits         = _outfits.Where(o => o != null && o.Go != null).Select(o => Describe(o, platform)).ToList(),
                AvatarChecks    = _ownAvatarResults,
                Run             = _run,
                Progress        = SendProgress,
                Checking        = _checking,
                CheckNumber     = _checkNumber,
                CheckTotal      = _checkTotal,
                QuestionInPanel = IsBatchRunning && _run.InProgress?.stage == UploadStage.Confirming && SdkCompat.RightsQuestionIsOpen(),
                Busy            = IsBusy,
                Notice          = _notice,
                NoticeTone      = _noticeTone
            };
        }

        private StudioOutfit Describe(OutfitEntry o, UploadPlatform platform)
        {
            var described = new StudioOutfit
            {
                Name          = o.Name,
                VariantName   = o.VariantName,
                BaseName      = o.IsVariant ? o.BaseName : null,
                Queued        = o.IncludeInBatch,
                ActiveInScene = IsShownActive(o),
                BlueprintId   = o.BlueprintId ?? "",
                Platforms     = PlatformsOf(o),
                Freshness     = _checks.FreshnessOf(o.Name, platform),
                Sdk           = _checks.Find(o.Name, platform),
                Own           = _ownResults.TryGetValue(o.Name, out var own) ? own : new List<CheckResult>(),
                Upload        = UploadOf(o),
                Items         = _items.Where(i => i.Go != null).Select(i => new StudioItem
                {
                    Name = i.Name, Included = ItemIncludedFor(o.Name, i.Name), ByDefault = ItemDefaultOn(i.Name)
                }).ToList(),
                Blendshapes   = o.BlendShapes.Count,
                FaceEmo       = GetFaceEmoName(o.SettingsName) ?? "",
                LastUploads   = LastUploadsOf(o)
            };
            if (TryGetVramFor(o, out var split))   // worked out in the background, starting with the selected one
            {
                string Size(long bytes) => _texts.Number(bytes / 1048576.0) + " MiB";
                described.MemorySplit = _texts.MemorySplit(Size(split.Body), Size(split.Outfit), Size(split.Items));
            }
            return described;
        }

        /// <summary>An outfit can be uploaded for several platforms. What counts for its status is the upload at
        /// hand, then one that is still to come, then one that did not work out.</summary>
        private UploadItem UploadOf(OutfitEntry o)
        {
            if (_run == null || _avatarRoot == null || _run.avatarInstance != _avatarRoot.GetInstanceID()) return null;
            var uploads = _run.items.Where(i => i.outfit == o.Name).ToList();
            return uploads.FirstOrDefault(i => _run.active && i == _run.InProgress)
                ?? uploads.FirstOrDefault(i => !i.IsDone)
                ?? uploads.FirstOrDefault(i => i.outcome != UploadOutcome.Confirmed)
                ?? uploads.FirstOrDefault();
        }

        private List<(UploadPlatform, string)> LastUploadsOf(OutfitEntry o)
        {
            var list = new List<(UploadPlatform, string)>();
            void Add(UploadPlatform platform, string stamp)
            {
                if (TryReadStamp(stamp, out var time)) list.Add((platform, _texts.Ago(DateTime.Now - time)));
            }
            Add(UploadPlatform.Windows, o.Data?.lastUploadWindows);
            Add(UploadPlatform.Android, o.Data?.lastUploadAndroid);
            Add(UploadPlatform.iOS, o.Data?.lastUploadIOS);
            return list;
        }

        /// <summary>A message in the new view. The classic one has its status line.</summary>
        private void Notify(string text, Tone tone)
        {
            if (!_studioOpen) return;
            _notice = text;
            _noticeTone = tone;
            Repaint();
        }

        // ---- Pictures ---------------------------------------------------------------------------
        //  Unity renders the prefab's picture in the background and only keeps the latest ones, so
        //  every picture is copied once, without its grey background if that can be told from the outfit.
        [NonSerialized] private readonly Dictionary<GameObject, (Texture2D image, bool cutOut)> _pictures =
            new Dictionary<GameObject, (Texture2D, bool)>();
        [NonSerialized] private readonly HashSet<GameObject> _picturesDue = new HashSet<GameObject>();

        Texture2D IStudioActions.Preview(string outfit, out bool cutOut)
        {
            cutOut = false;
            var go = Entry(outfit)?.Go;
            if (go == null) return null;
            if (!_pictures.TryGetValue(go, out var picture)) _picturesDue.Add(go);
            cutOut = picture.cutOut;
            return picture.image;
        }

        private void LoadPictures()
        {
            foreach (var go in _picturesDue.ToList())
            {
                var prefab = go != null ? PrefabOf(go) : null;
                var picture = prefab != null ? AssetPreview.GetAssetPreview(prefab) : null;
                if (picture == null && prefab != null && AssetPreview.IsLoadingAssetPreview(prefab.GetInstanceID())) continue;

                _picturesDue.Remove(go);
                if (go == null) continue;
                _pictures[go] = default;   // no picture, also if the copy fails: then once is enough
                _studioStale = true;
                if (picture != null) _pictures[go] = CopyOf(picture);
            }
        }

        /// <summary>The prefab that is this outfit and nothing else. If the avatar is a prefab, too, the first
        /// source is only the outfit's place inside of that one. Null when the outfit has no prefab of its own.</summary>
        private static GameObject PrefabOf(GameObject outfit)
        {
            var source = PrefabUtility.GetCorrespondingObjectFromSource(outfit);
            while (source != null && source.transform.parent != null) source = PrefabUtility.GetCorrespondingObjectFromSource(source);
            return source;
        }

        private static (Texture2D image, bool cutOut) CopyOf(Texture2D picture)
        {
            var format = picture.graphicsFormat;
            if (picture.isReadable && CutOut(picture) is byte[] pixels)
            {
                var cut = Empty(GraphicsFormatUtility.GetGraphicsFormat(TextureFormat.RGBA32, GraphicsFormatUtility.IsSRGBFormat(format)));
                cut.SetPixelData(pixels, 0);
                cut.Apply(false, true);
                return (cut, true);
            }
            var copy = Empty(format);
            Graphics.CopyTexture(picture, 0, 0, copy, 0, 0);
            return (copy, false);

            Texture2D Empty(GraphicsFormat f) =>
                new Texture2D(picture.width, picture.height, f, TextureCreationFlags.None) { hideFlags = HideFlags.HideAndDontSave };
        }

        /// <summary>The picture without its grey background. Null if that is not certain.</summary>
        private static byte[] CutOut(Texture2D picture)
        {
            var colours = picture.GetPixels32();
            var pixels = new byte[colours.Length * 4];
            for (int i = 0; i < colours.Length; i++)
            {
                pixels[i * 4]     = colours[i].r;
                pixels[i * 4 + 1] = colours[i].g;
                pixels[i * 4 + 2] = colours[i].b;
                pixels[i * 4 + 3] = 255;
            }
            return Cutout.ClearBackground(pixels, picture.width) ? pixels : null;
        }

        private void DropPictures()
        {
            foreach (var picture in _pictures.Values)
                if (picture.image != null) DestroyImmediate(picture.image);
            _pictures.Clear();
            _picturesDue.Clear();
            _studioStale = true;   // the view still shows them
        }

        // ============================================================
        //  What the person wants
        // ============================================================
        void IStudioActions.ShowMenu(Rect below, List<MenuChoice> choices)
        {
            var menu = new GenericMenu();
            foreach (var choice in choices)
            {
                if (choice.Text == null) { menu.AddSeparator(""); continue; }
                // In a menu, "/" would open a submenu, and " #x" or " _x" at the end would be read as a shortcut.
                var text = new GUIContent(Regex.Replace(choice.Text.Replace('/', '\u2215'), " (?=[%#&_])", "\u00A0"));
                if (choice.Action == null) menu.AddDisabledItem(text, choice.Checked);
                else                       menu.AddItem(text, choice.Checked, choice.Action.Invoke);
            }
            menu.DropDown(below);
        }

        // ---- Avatar and platform ----------------------------------------------------------------

        void IStudioActions.SelectAvatar(int id)
        {
            var avatar = EditorUtility.InstanceIDToObject(id) as GameObject;
            if (IsBusy || avatar == null) return;
            SelectAvatar(avatar);
            RefreshStudio();
        }

        void IStudioActions.Rescan()
        {
            if (IsBusy) return;
            DropPictures();
            ScanScene();
            RefreshStudio();
        }

        void IStudioActions.SwitchPlatform(UploadPlatform platform) => AfterGui(() =>
        {
            if (IsBusy || !EditorUtility.DisplayDialog(_texts.SwitchPlatformTitle(_texts.Platform(platform)), _texts.SwitchPlatformText,
                    _texts.Switch, _texts.Cancel)) return;
            if (!SwitchPlatform(platform))
                Notify(_texts.Explain(new UploadItem { platform = platform, reason = UploadReason.PlatformUnavailable }), Tone.Error);
        });

        void IStudioActions.CreateFolder() => AfterGui(() =>
        {
            CreateSetupFolders();
            ShowInScene(_outfitsParent);
        });

        void IStudioActions.ShowFolder() => ShowInScene(_outfitsParent);

        // ---- One outfit -------------------------------------------------------------------------

        void IStudioActions.SetQueued(List<string> outfits, bool queued)
        {
            SetIncluded(_outfits.Where(o => o != null && outfits.Contains(o.Name)), queued);
            RefreshStudio();
        }

        void IStudioActions.SwitchSceneTo(string outfit)
        {
            var entry = Entry(outfit);
            if (entry != null && !IsBusy) ActivateOutfit(entry);
        }

        void IStudioActions.ShowInHierarchy(string outfit) => ShowInScene(Entry(outfit)?.Go);

        void IStudioActions.SetBlueprintId(string outfit, string id)
        {
            var entry = Entry(outfit);
            if (entry == null || IsBusy) return;
            SaveBlueprintId(entry, id);
            // The avatar in the scene must not keep the ID this outfit had until now.
            string removedId = IsShownActive(entry) ? SetAvatarId(entry.BlueprintId) : null;
            if (removedId != null) ReportRemovedBlueprintId(entry, removedId);
            _checks.MarkEdited(outfit);
            OwnChecksDue();   // also of the others: two outfits may share this ID now, or no longer
            RefreshStudio();
        }

        void IStudioActions.SetPlatform(string outfit, UploadPlatform platform, bool on)
        {
            var entry = Entry(outfit);
            if (entry == null || entry.IsVariant || IsBusy) return;
            if (platform == UploadPlatform.Windows) entry.BuildWindows = on;
            if (platform == UploadPlatform.Android) entry.BuildAndroid = on;
            if (platform == UploadPlatform.iOS)     entry.BuildIOS = on;
            SavePlatforms(entry);
            OwnChecksDue();
            RefreshStudio();
        }

        void IStudioActions.SetItem(string outfit, string item, bool included)
        {
            if (IsBusy) return;
            SetItemIncluded(outfit, item, included);
            _checks.MarkEdited(outfit);
            OwnChecksDue();
            RefreshStudio();
        }

        string IStudioActions.VariantNameProblem(string outfit, string name)
        {
            var entry = Entry(outfit);
            return entry == null || ValidateVariantName(entry, name) == null ? null : _texts.VariantNameTaken(VariantRecordName(outfit, name));
        }

        void IStudioActions.AddVariant(string outfit, string name)
        {
            var entry = Entry(outfit);
            if (entry == null || IsBusy) return;
            AddVariant(entry, name);
            // Choosing its items is the next thing to do.
            _studioUi.selected = VariantRecordName(outfit, name);
            _studioUi.tab = StudioTab.Details;
            _studioUi.detailOpen = true;
            RefreshStudio();
        }

        void IStudioActions.RemoveVariant(string outfit) => AfterGui(() =>
        {
            var entry = Entry(outfit);
            if (entry == null || !entry.IsVariant || IsBusy) return;
            if (!EditorUtility.DisplayDialog(_texts.RemoveVariantTitle(entry.Name), _texts.RemoveVariantText, _texts.Remove, _texts.Cancel)) return;
            ForgetVariant(entry);
            _checks.Forget(outfit);   // another variant may get the same name
            if (_studioUi.selected == outfit) _studioUi.selected = entry.BaseName;
        });

        // ---- The batch --------------------------------------------------------------------------

        void IStudioActions.Simulate(List<UploadItem> again, SimulatedEnding ending)
        {
            if (IsBusy || _avatarRoot == null) return;
            var uploads = again ?? UploadPlanner.Plan(_outfits.Where(o => o != null && o.Go != null && o.IncludeInBatch).Select(Planned), GetCurrentPlatform());
            if (uploads.Count > 0) Begin(SimulateAsync(uploads, ending));
        }

        private async Task SimulateAsync(List<UploadItem> uploads, SimulatedEnding ending)
        {
            var run = UploadRun.Start(uploads, _avatarRoot.name, _avatarRoot.GetInstanceID(), GetCurrentPlatform(), _avatarVersion, simulated: true);
            var stop = new CancellationTokenSource();
            _run = run;
            _simulation = stop;

            void Changed()
            {
                if (this == null || _run != run) return;   // window closed, or back in the classic view
                SaveRun();
                if (run.InProgress?.stage != UploadStage.Uploading) _sendProgress = -1;
                Repaint();
            }

            Changed();
            try
            {
                var runner = new UploadRunner(run, new SimulatedUploadBackend(run, run.startedOn, ending, sent: share => _sendProgress = share), Changed);
                while (await runner.RunAsync(stop.Token) == RunEnd.WaitingForPlatform) { }   // its switch takes no time
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                run.CancelRemaining();
            }
            run.active = false;
            run.announced = true;   // the view shows the result, nothing else has to
            Changed();
        }

        void IStudioActions.Cancel()
        {
            if (IsChecking) _checksWanted?.Cancel();
            else            CancelRun();
        }

        void IStudioActions.DismissResults()
        {
            if (IsBatchRunning) return;
            _run = null;
            SaveRun();
            RefreshStudio();
        }

        void IStudioActions.DismissNotice()
        {
            _notice = "";
            RefreshStudio();
        }

        // ---- The rest ---------------------------------------------------------------------------

        void IStudioActions.SetLanguage(UiLanguage language)
        {
            EditorPrefs.SetInt(PREFS_LANGUAGE, (int)language);
            _texts = Texts.For(language);
            _notice = "";
            OwnChecksDue();
            _ownResults.Clear();   // they are texts, too
            _studio?.RemoveFromHierarchy();
            _studio = null;
            BuildStudio();
        }

        void IStudioActions.SetReduceMotion(bool on)
        {
            _reduceMotion = on;
            EditorPrefs.SetBool(PREFS_STILL, on);
            RefreshStudio();
        }

        void IStudioActions.DryRun() => AfterGui(RunDryRun);

        void IStudioActions.OpenLog()
        {
            if (File.Exists(UPLOAD_LOG_PATH)) OpenUploadLog();
            else                              Notify(_texts.NoLogYet, Tone.Neutral);
        }

        void IStudioActions.OpenSdkPanel() => AfterGui(SdkCompat.OpenPanel);

        void IStudioActions.OpenClassicView(string outfit) => AfterGui(() =>
        {
            var entry = Entry(outfit);
            LeaveStudio();
            if (entry == null) return;
            entry.DetailsExpanded = true;
            _mainPage = string.IsNullOrWhiteSpace(entry.BlueprintId) ? 1 : 0;
        });

        VisualElement IStudioActions.CreateDefaultsPage()
        {
            var page = new IMGUIContainer(() =>
            {
                InitStyles();
                _tipsDrawnThisPass.Clear();
                DrawNewOutfitSetupSection(true);
            });
            page.style.flexGrow = 1;
            return page;
        }

        /// <summary>"Animation effects" in the Windows settings. Elsewhere Unity offers no way to find out.</summary>
        private static bool SystemReducesMotion()
        {
#if UNITY_EDITOR_WIN
            const uint SPI_GETCLIENTAREAANIMATION = 0x1042;
            int animated = 1;
            try { return SystemParametersInfo(SPI_GETCLIENTAREAANIMATION, 0, ref animated, 0) && animated == 0; }
            catch (Exception) { return false; }   // only a default, the menu has the setting
#else
            return false;
#endif
        }

#if UNITY_EDITOR_WIN
        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
        private static extern bool SystemParametersInfo(uint action, uint parameter, ref int value, uint notify);
#endif
    }
}
