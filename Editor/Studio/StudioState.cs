// ============================================================
//  VRC Outfit Batch Uploader — what the new view shows and asks for
//
//  The view gets one StudioState and draws it. Everything it wants
//  done goes through IStudioActions. The window implements both
//  sides in OutfitStudioHost.cs. The files in this folder know
//  neither UnityEditor nor the VRChat SDK, so the same views also
//  run outside Unity: tools/view-check.py tests and draws them.
// ============================================================

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace ShiroTools
{
    internal struct StudioItem
    {
        public string Name;
        public bool Included;
        public bool ByDefault;
    }

    /// <summary>One outfit or variant, as it is right now.</summary>
    internal sealed class StudioOutfit
    {
        public string Name = "";        // unique: the name it is saved under
        public string VariantName;      // null for an outfit
        public string BaseName;         // the outfit a variant belongs to; null for an outfit
        public bool Queued;
        public bool ActiveInScene;
        public string BlueprintId = "";
        public List<UploadPlatform> Platforms = new List<UploadPlatform>();

        public Freshness Freshness;     // of the SDK's report, for the current platform
        public CheckReport Sdk;
        public List<CheckResult> Own = new List<CheckResult>();

        /// <summary>Its upload in the run at hand, or its result until the run is dismissed.</summary>
        public UploadItem Upload;

        public List<StudioItem> Items = new List<StudioItem>();
        public int Blendshapes;
        public string FaceEmo = "";
        public List<(UploadPlatform platform, string when)> LastUploads = new List<(UploadPlatform, string)>();
        public string MemorySplit = "";   // this tool's own estimate, "" while it is being worked out

        public bool IsVariant => BaseName != null;
        public string Group => BaseName ?? Name;
        public string ShortName => VariantName ?? Name;
        public bool IsNew => string.IsNullOrWhiteSpace(BlueprintId);

        public int OwnCount(CheckSeverity severity) => Own.Count(r => r.Severity == severity);

        public WorkspaceStatus Status => WorkspaceStatus.OfOutfit(Freshness, Sdk != null && Sdk.Known, Sdk?.Blocking ?? 0, Sdk?.Warnings ?? 0,
            OwnCount(CheckSeverity.Blocking), OwnCount(CheckSeverity.Warning));
    }

    internal sealed class StudioState
    {
        public Texts Texts = Texts.English;
        public bool Dark = true;
        public bool ReduceMotion;

        public List<(int id, string name)> Avatars = new List<(int, string)>();
        public int AvatarId;
        public string Avatar = "";              // "" = none selected
        public string FolderName = "Outfits";
        public string ItemsFolderName = "Items";
        public bool HasFolder;
        public UploadPlatform Platform;
        public List<StudioOutfit> Outfits = new List<StudioOutfit>();
        public List<CheckResult> AvatarChecks = new List<CheckResult>();   // concern every outfit

        public UploadRun Run;                   // at hand, or the last one until it is dismissed
        public float Progress = -1;             // of the upload at hand, 0…1; below 0 = cannot be measured now
        public string Checking = "";            // the outfit the SDK is checking right now
        public int CheckNumber, CheckTotal;     // its place among those to be checked
        public bool QuestionInPanel;            // the SDK's rights question waits inside its own panel
        public bool Busy;                       // something runs that a change would disturb

        public string Notice = "";              // the window's last message
        public Tone NoticeTone;

        public bool HasAvatar => Avatar.Length > 0;
        public bool RunActive => Run != null && Run.active;
        public bool HasResults => Run != null && !Run.active;

        /// <summary>Someone has to answer whether they own the rights. A simulated run only shows the moment.</summary>
        public bool ConfirmationPending => RunActive && (QuestionInPanel || Run.simulated && Run.InProgress?.stage == UploadStage.Confirming);

        public float ProgressOfRun => Run == null || Run.Total == 0 ? 0 : (Run.DoneCount + Mathf.Clamp01(Progress)) / Run.Total;
        public StudioOutfit Find(string name) => Outfits.FirstOrDefault(o => o.Name == name);
        public List<StudioOutfit> Queue => Outfits.Where(o => o.Queued).ToList();
        public List<StudioOutfit> VariantsOf(string outfit) => Outfits.Where(o => o.BaseName == outfit).ToList();
    }

    internal struct MenuChoice
    {
        public string Text;      // null = a dividing line
        public bool Checked;
        public Action Action;    // null = cannot be chosen now
    }

    internal enum StudioPage { Outfits, New, Defaults }
    internal enum StudioTab { Checks, Performance, Details }

    [Serializable]
    internal sealed class StudioDraft
    {
        public string field = "";
        public string text = "";
    }

    /// <summary>Where the person is in the view. Saved with the window, so a script reload brings back the
    /// same page, selection, search and unfinished input.</summary>
    [Serializable]
    internal sealed class StudioUi
    {
        public string selected = "";
        public StudioPage page;
        public StudioTab tab;
        public string search = "";
        public bool asList;
        public bool detailOpen;     // narrow window: the details are shown instead of the list
        public bool queueOpen;
        public bool reviewing;
        public bool adding;
        public SimulatedEnding ending;
        public float outfitsScroll, newScroll, detailScroll;
        public List<StudioDraft> drafts = new List<StudioDraft>();

        public float ListScroll
        {
            get => page == StudioPage.New ? newScroll : outfitsScroll;
            set
            {
                if (page == StudioPage.New) newScroll = value;
                else                        outfitsScroll = value;
            }
        }

        public string Draft(string field) => drafts.FirstOrDefault(d => d.field == field)?.text;

        public void SetDraft(string field, string text)
        {
            drafts.RemoveAll(d => d.field == field);
            if (text != null) drafts.Add(new StudioDraft { field = field, text = text });
        }
    }

    internal interface IStudioActions
    {
        void ShowMenu(Rect below, List<MenuChoice> choices);

        void SelectAvatar(int id);
        void Rescan();
        void SwitchPlatform(UploadPlatform platform);
        void CreateFolder();
        void ShowFolder();

        void SetQueued(List<string> outfits, bool queued);
        Texture2D Preview(string outfit, out bool cutOut);   // null = none, or not loaded yet. Cut out = without its background.

        void Check(List<string> outfits);
        void Show(CheckResult result);
        void Fix(string outfit, CheckResult result);

        void SwitchSceneTo(string outfit);
        void ShowInHierarchy(string outfit);
        void SetBlueprintId(string outfit, string id);
        void SetPlatform(string outfit, UploadPlatform platform, bool on);
        void SetItem(string outfit, string item, bool included);
        string VariantNameProblem(string outfit, string name);   // null = can be used
        void AddVariant(string outfit, string name);
        void RemoveVariant(string outfit);

        void Simulate(List<UploadItem> again, SimulatedEnding ending);   // null = the queue
        void Cancel();                           // the run or the checks at hand
        void DismissResults();
        void DismissNotice();

        void SetLanguage(UiLanguage language);
        void SetReduceMotion(bool on);
        void DryRun();
        void OpenLog();
        void OpenSdkPanel();
        void OpenClassicView(string outfit);     // null = as it was
        VisualElement CreateDefaultsPage();
    }
}
