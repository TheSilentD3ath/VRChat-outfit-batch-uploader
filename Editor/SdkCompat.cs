// ============================================================
//  VRC Outfit Batch Uploader — SDK / Unity compatibility layer
//
//  The one place that touches the VRChat SDK beyond its public
//  upload call, and Unity internals. What lives here:
//    • the SDK's builder, also while its panel is closed;
//    • signing in with the login the SDK has stored;
//    • the SDK's rights question (asked by the SDK, answered by a
//      person — never by this tool);
//    • the results of the SDK's avatar checks, and its figures;
//    • which file VRChat serves for an avatar.
//
//  Only public SDK types appear as types here. Everything else is
//  looked up by name: when an SDK update moves it, one feature
//  reports "not available" and the plugin still compiles. How the
//  SDK behaves was read from its source, versions 3.8.0 to 3.10.7;
//  see project-memory/SDK_NOTES.md.
// ============================================================

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.Core;
using VRC.SDK3A.Editor;
using VRC.SDKBase;
using VRC.SDKBase.Editor.Api;   // VRCApi, VRCAvatar
using VRC.SDKBase.Validation.Performance;
using VRC.SDKBase.Validation.Performance.Stats;

namespace ShiroTools
{
    internal static class SdkCompat
    {
        // ---- Cached lookups (null = known-missing, don't re-warn) ----
        private static readonly Dictionary<string, MethodInfo> _methods =
            new Dictionary<string, MethodInfo>();
        private static readonly Dictionary<string, Type> _types =
            new Dictionary<string, Type>();
        private static readonly HashSet<string> _warned = new HashSet<string>();

        /// <summary>Resolves an SDK type by its simple name, once, across the loaded assemblies.
        /// Use this instead of typeof() for anything that is not documented public SDK API:
        /// typeof() is a compile-time reference, so a class the SDK moves or removes stops the
        /// WHOLE plugin from compiling — a name lookup only switches off the one feature.</summary>
        private static Type FindType(string simpleName, string feature)
        {
            if (_types.TryGetValue(simpleName, out var cached)) return cached;

            Type found = null;
            // SDK assemblies first — on a hit nothing else gets scanned.
            var assemblies = AppDomain.CurrentDomain.GetAssemblies()
                .OrderBy(a => IsSdkAssembly(a) ? 0 : 1);
            foreach (var asm in assemblies)
            {
                Type[] candidates;
                try { candidates = asm.GetTypes(); }
                catch (ReflectionTypeLoadException ex) { candidates = ex.Types; }   // partly loadable
                catch (Exception) { continue; }
                if (candidates == null) continue;

                found = candidates.FirstOrDefault(t => t != null && t.Name == simpleName);
                if (found != null) break;
            }

            if (found == null && _warned.Add("type::" + simpleName))
                Debug.LogWarning($"[OutfitBatchUploader] {feature}: type '{simpleName}' not found in this SDK version — feature disabled, manual flow still works.");

            _types[simpleName] = found;   // cache the miss too
            return found;
        }

        private static bool IsSdkAssembly(Assembly assembly)
        {
            try { return (assembly.GetName().Name ?? "").IndexOf("VRC", StringComparison.OrdinalIgnoreCase) >= 0; }
            catch (Exception) { return false; }   // nameless / dynamic assembly — not the SDK
        }

        /// <summary>Resolves a method once and caches the result (hits and misses alike).
        /// Pass <paramref name="signature"/> when the SDK/Unity type has overloads of this
        /// name — a name-only lookup would otherwise throw AmbiguousMatchException.</summary>
        private static MethodInfo FindMethod(Type type, string name, BindingFlags flags, string feature,
                                             Type[] signature = null)
        {
            string key = type.FullName + "::" + name +
                         (signature == null ? "" : "(" + string.Join(",", signature.Select(t => t.Name)) + ")");
            if (_methods.TryGetValue(key, out var cached)) return cached;

            MethodInfo m;
            try
            {
                m = signature != null
                    ? type.GetMethod(name, flags, null, signature, null)
                    : type.GetMethod(name, flags);
            }
            catch (AmbiguousMatchException)
            {
                // Overloads exist but the caller binds arguments by name/type anyway
                // (UpdateAvatarImageAsync) — take the first by name.
                m = type.GetMethods(flags).FirstOrDefault(x => x.Name == name);
            }

            if (m == null && _warned.Add(key))
                Debug.LogWarning($"[OutfitBatchUploader] {feature}: '{type.Name}.{name}' not found in this SDK/Unity version — feature disabled, manual flow still works.");

            _methods[key] = m;   // cache the miss too — lookups are per-repaint otherwise
            return m;
        }

        /// <summary>A field of the type or one of its base types, whatever its visibility. Null when missing.</summary>
        private static FieldInfo FindField(Type type, string name)
        {
            const BindingFlags ANY = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static |
                                     BindingFlags.Instance | BindingFlags.DeclaredOnly;
            for (var t = type; t != null; t = t.BaseType)
            {
                var field = t.GetField(name, ANY);
                if (field != null) return field;
            }
            return null;
        }

        // ============================================================
        //  The builder, with or without an open SDK panel
        // ============================================================
        //  The SDK's builder belongs to a VRCSdkControlPanel object, but neither finding it nor
        //  building and uploading with it touches the panel's interface. So while no panel is open,
        //  a panel object that is never shown takes its place. Unity finds that same object when the
        //  person opens the panel from the menu, and shows it: there is only ever one.
        private static VRCSdkControlPanel _hiddenPanel;
        private static int _holds;

        /// <summary>True when the person has the SDK panel open, visible or in a background tab.</summary>
        public static bool PanelIsOpen =>
            VRCSdkControlPanel.window != null && VRCSdkControlPanel.window != _hiddenPanel;

        /// <summary>Keeps the SDK's builder available until the result is disposed, without opening a window.
        /// The person may open and close the SDK panel meanwhile.</summary>
        public static IDisposable HoldPanel()
        {
            _holds++;
            EnsurePanel();
            return new PanelHold();
        }

        private static void EnsurePanel()
        {
            if (VRCSdkControlPanel.window != null) return;
            var existing = Resources.FindObjectsOfTypeAll<VRCSdkControlPanel>().FirstOrDefault(p => p != null);
            if (existing != null) VRCSdkControlPanel.window = existing;
            else                  CreateHiddenPanel();
        }

        private sealed class PanelHold : IDisposable
        {
            private bool _released;
            public void Dispose()
            {
                if (_released) return;
                _released = true;
                if (--_holds == 0) DropHiddenPanel();
            }
        }

        private static void CreateHiddenPanel()
        {
            var panel = ScriptableObject.CreateInstance<VRCSdkControlPanel>();   // registers itself as VRCSdkControlPanel.window
            panel.titleContent = new GUIContent("VRChat SDK");
            // Opened from the menu, it becomes the person's own panel. From then on it is not ours to close.
            panel.rootVisualElement.RegisterCallback<AttachToPanelEvent>(_ =>
            {
                if (_hiddenPanel == panel) _hiddenPanel = null;
            });
            _hiddenPanel = panel;
            AssemblyReloadEvents.beforeAssemblyReload -= DropHiddenPanel;
            AssemblyReloadEvents.beforeAssemblyReload += DropHiddenPanel;
        }

        private static void DropHiddenPanel()
        {
            var panel = _hiddenPanel;
            _hiddenPanel = null;
            if (panel != null) UnityEngine.Object.DestroyImmediate(panel);
        }

        /// <summary>The SDK's own lookup logs an error every time it finds no panel, so look first.</summary>
        public static bool TryGetBuilder(out IVRCSdkAvatarBuilderApi builder)
        {
            builder = null;
            if (_holds > 0) EnsurePanel();
            return VRCSdkControlPanel.window != null && VRCSdkControlPanel.TryGetBuilder(out builder) && builder != null;
        }

        /// <summary>Opens or focuses the SDK panel. Only on a click.</summary>
        public static void OpenPanel()
        {
            if (PanelIsOpen) VRCSdkControlPanel.window.Focus();
            else if (!EditorApplication.ExecuteMenuItem("VRChat SDK/Show Control Panel"))
                Debug.LogWarning("[OutfitBatchUploader] Could not open the VRChat SDK panel from its menu.");
        }

        // ============================================================
        //  Signing in
        // ============================================================
        public enum Readiness
        {
            Ready,
            NotSignedIn,   // there is no login, or VRChat does not accept it: someone has to sign in
            NoAnswer,      // VRChat could not be asked; the same login may work in a moment
            NoBuilder
        }

        public static bool IsSignedIn => APIUser.IsLoggedIn;

        /// <summary>Everything an upload needs from the SDK. Call while holding the panel.</summary>
        public static async Task<Readiness> GetReadyAsync()
        {
            return TryGetBuilder(out _) ? await RestoreLoginAsync() : Readiness.NoBuilder;
        }

        /// <summary>Signs in with the login the SDK itself has stored, the way opening its panel does. The
        /// login data stays inside the SDK.</summary>
        private static async Task<Readiness> RestoreLoginAsync()
        {
            if (APIUser.IsLoggedIn) return Readiness.Ready;

            API.SetOnlineMode(true);
            if (!ConfigManager.RemoteConfig.IsInitialized())
            {
                var loaded = new TaskCompletionSource<bool>();
                ConfigManager.RemoteConfig.Init(() => loaded.TrySetResult(true), () => loaded.TrySetResult(false));
                await Task.WhenAny(loaded.Task, Task.Delay(15000));
            }
            if (APIUser.IsLoggedIn) return Readiness.Ready;      // the open panel was faster
            if (!ApiCredentials.Load()) return Readiness.NotSignedIn;

            int status = 0;   // stays 0 when there is no answer at all; a login that is not accepted is a 401
            var answer = new TaskCompletionSource<bool>();
            APIUser.InitialFetchCurrentUser(c => answer.TrySetResult(true), c => { status = c.Code; answer.TrySetResult(false); });
            await Task.WhenAny(answer.Task, Task.Delay(30000));
            if (!APIUser.IsLoggedIn)
                return status == 0 || UploadProblem.IsTrouble(status) ? Readiness.NoAnswer : Readiness.NotSignedIn;

            // The SDK panel only loads this after its own login. Without it, it would not offer iOS.
            if (ApiUserPlatforms.CurrentUserPlatforms == null && APIUser.CurrentUser != null)
                ApiUserPlatforms.Fetch(APIUser.CurrentUser.id, _ => { }, null);
            return Readiness.Ready;
        }

        // ============================================================
        //  The rights question
        // ============================================================
        /// <summary>Lets the SDK check the upload rights for an avatar. The SDK asks its question once per
        /// avatar and editor session — as a Unity dialog, or inside its panel when that is open. This tool
        /// never answers it. False = answered with no. SDK 3.8.0 has no such call and asks during the
        /// upload instead; the result is then true, and the SDK's question still comes.</summary>
        public static async Task<bool> AskForRightsAsync(VRCAvatar avatar, CancellationToken token)
        {
            var type = FindType("VRCCopyrightAgreement", "Asking for upload rights before the build");
            var ask = type == null ? null : FindMethod(type, "CheckCopyrightAgreement",
                BindingFlags.Public | BindingFlags.Static, "Asking for upload rights before the build");
            if (ask == null) return true;

            // The call wants a PipelineManager that carries an ID. A temporary one leaves the avatar alone.
            var carrier = new GameObject("~OutfitUploaderRights") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var pipeline = carrier.AddComponent<PipelineManager>();
                pipeline.blueprintId = avatar.ID;

                var question = (Task)ask.Invoke(null, new object[] { pipeline, avatar });
                var cancelled = new TaskCompletionSource<bool>();
                using (token.Register(() => cancelled.TrySetResult(true)))
                    await Task.WhenAny(question, cancelled.Task);
                token.ThrowIfCancellationRequested();   // the question may stay open in the SDK panel; it leads nowhere now

                await question;
                return true;
            }
            catch (Exception ex) when (!(ex is OperationCanceledException) &&
                                       UploadProblem.From(Unwrap(ex)).Kind == ProblemKind.RightsDeclined)
            {
                return false;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(carrier);
            }
        }

        private static Exception Unwrap(Exception ex) =>
            ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;

        /// <summary>True while the question is open inside the SDK panel, where it is easy to miss. As a Unity
        /// dialog it stops the editor, so there is nothing to look for.</summary>
        public static bool RightsQuestionIsOpen()
        {
            if (!PanelIsOpen) return false;
            var place = VRCSdkControlPanel.window.rootVisualElement?.Q("section-3");
            return place != null && place.Children().Any(c => c.GetType().Name == "Modal" && !c.ClassListContains("d-none"));
        }

        // ============================================================
        //  The SDK's avatar checks
        // ============================================================
        /// <summary>Runs the checks of the SDK's Builder tab for the avatar as it is in the scene right now, and
        /// measures it. Tools that change the avatar during the build have not run yet; the SDK checks again then.</summary>
        public static CheckReport RunAvatarChecks(GameObject avatar)
        {
            if (avatar == null || !avatar.TryGetComponent<VRC_AvatarDescriptor>(out var descriptor))
                return NotChecked(CheckObstacle.NoDescriptor);
            if (BuildPipeline.isBuildingPlayer) return NotChecked(CheckObstacle.UnityIsBuilding);

            var report = Validate(descriptor);
            try { report.Performance = Measure(avatar); }
            catch (Exception ex) { report.Error = ex.Message; }
            return report;
        }

        private static CheckReport Validate(VRC_AvatarDescriptor descriptor)
        {
            using (HoldPanel())
            {
                if (!TryGetBuilder(out var builder)) return NotChecked(CheckObstacle.NoBuilder);
                var panel = VRCSdkControlPanel.window;

                var run = FindMethod(builder.GetType(), "CreateValidationsGUI",
                    BindingFlags.Public | BindingFlags.Instance, "Showing the SDK's avatar checks");
                var selected = FindField(builder.GetType(), "_selectedAvatar");
                if (run == null || selected == null) return NotChecked(CheckObstacle.OutOfReach);

                // Both are static: put back what an open panel was working with.
                var instance = FindField(builder.GetType(), "_instance");
                object selectedBefore = selected.GetValue(null), instanceBefore = instance?.GetValue(null);
                try
                {
                    selected.SetValue(null, descriptor);
                    run.Invoke(builder, new object[] { new VisualElement() });
                    return ReadChecks(panel);
                }
                catch (Exception ex)
                {
                    return NotChecked(CheckObstacle.SdkError, Unwrap(ex).Message);
                }
                finally
                {
                    selected.SetValue(null, selectedBefore);
                    instance?.SetValue(null, instanceBefore);
                    if (PanelIsOpen && !ReferenceEquals(selectedBefore, descriptor)) AskPanelToCheckAgain(builder);
                }
            }
        }

        /// <summary>What the SDK's last checks found, for example those of a build that just failed.</summary>
        public static CheckReport ReadLastChecks() =>
            VRCSdkControlPanel.window == null
                ? NotChecked(CheckObstacle.NoBuilder)
                : ReadChecks(VRCSdkControlPanel.window);

        private static CheckReport NotChecked(CheckObstacle obstacle, string error = "") =>
            new CheckReport { Obstacle = obstacle, Error = error, CheckedAt = DateTime.Now };

        private static void AskPanelToCheckAgain(object builder)
        {
            var handler = builder.GetType().GetProperty("OnShouldRevalidate")?.GetValue(builder) as EventHandler;
            handler?.Invoke(builder, EventArgs.Empty);
        }

        private static CheckReport ReadChecks(VRCSdkControlPanel panel)
        {
            var finished = panel.GetType().GetProperty("CheckedForIssues")?.GetValue(panel) as bool?;
            var errors = FindField(panel.GetType(), "GUIErrors");
            var warnings = FindField(panel.GetType(), "GUIWarnings");
            if (finished != true || errors == null || warnings == null)
                return NotChecked(CheckObstacle.NotFinished);

            var report = new CheckReport { Known = true, CheckedAt = DateTime.Now };
            AddResults(report, errors.GetValue(panel), CheckSeverity.Blocking);
            AddResults(report, warnings.GetValue(panel), CheckSeverity.Warning);
            // The SDK shows its performance ranking and hints next to the warnings; neither needs a decision.
            AddResults(report, FindField(panel.GetType(), "GUIStats")?.GetValue(panel), CheckSeverity.Info, CheckResult.PERFORMANCE);
            AddResults(report, FindField(panel.GetType(), "GUIInfos")?.GetValue(panel), CheckSeverity.Info);
            return report;
        }

        private static void AddResults(CheckReport report, object issuesByObject, CheckSeverity severity, string title = "")
        {
            if (!(issuesByObject is IDictionary all)) return;
            foreach (DictionaryEntry entry in all)
            {
                if (!(entry.Value is IEnumerable issues)) continue;
                foreach (var issue in issues)
                {
                    string text = FindField(issue.GetType(), "issueText")?.GetValue(issue) as string;
                    if (string.IsNullOrWhiteSpace(text)) continue;
                    report.Results.Add(new CheckResult
                    {
                        Source   = CheckSource.Sdk,
                        Severity = severity,
                        Title    = title,
                        Text     = text.Trim(),
                        Select   = FindField(issue.GetType(), "showThisIssue")?.GetValue(issue) as Action,
                        Fix      = FindField(issue.GetType(), "fixThisIssue")?.GetValue(issue) as Action
                    });
                }
            }
        }

        // ---- Performance ----

        /// <summary>The SDK's figures and ranks for what would be uploaded right now. As in the build, everything
        /// below an object tagged EditorOnly is left out.</summary>
        private static PerformanceReport Measure(GameObject avatar)
        {
            var target = EditorUserBuildSettings.activeBuildTarget;
            bool mobile = target == BuildTarget.Android || target == BuildTarget.iOS;
            var stats = new AvatarPerformanceStats(mobile);
            AvatarPerformance.CalculatePerformanceStats(avatar.name, avatar, stats, mobile);

            var levels = new[] { PerformanceRating.Excellent, PerformanceRating.Good, PerformanceRating.Medium, PerformanceRating.Poor }
                .Select(rating => AvatarPerformanceStats.GetStatLevelForRating(rating, mobile)).ToArray();
            PerformanceRank RankOf(AvatarPerformanceCategory category) =>
                Enum.TryParse(stats.GetPerformanceRatingForCategory(category).ToString(), out PerformanceRank rank) ? rank : PerformanceRank.Unknown;

            var report = new PerformanceReport { Rank = RankOf(AvatarPerformanceCategory.Overall) };
            var withFigure = new HashSet<AvatarPerformanceCategory>
            {
                AvatarPerformanceCategory.None, AvatarPerformanceCategory.Overall, AvatarPerformanceCategory.AvatarPerformanceCategoryCount
            };
            void Add(MetricKind kind, AvatarPerformanceCategory category, double? value, Func<AvatarPerformanceStatsLevel, double> limit)
            {
                withFigure.Add(category);
                if (value != null)
                    report.Metrics.Add(new Metric { Kind = kind, Value = value.Value, Rank = RankOf(category), Limits = levels.Select(limit).ToArray() });
            }

            Add(MetricKind.Triangles,          AvatarPerformanceCategory.PolyCount,                   stats.polyCount,                    l => l.polyCount);
            Add(MetricKind.TextureMemory,      AvatarPerformanceCategory.TextureMegabytes,            stats.textureMegabytes,             l => l.textureMegabytes);
            Add(MetricKind.MaterialSlots,      AvatarPerformanceCategory.MaterialCount,               stats.materialCount,                l => l.materialCount);
            Add(MetricKind.SkinnedMeshes,      AvatarPerformanceCategory.SkinnedMeshCount,            stats.skinnedMeshCount,             l => l.skinnedMeshCount);
            Add(MetricKind.Meshes,             AvatarPerformanceCategory.MeshCount,                   stats.meshCount,                    l => l.meshCount);
            Add(MetricKind.Bones,              AvatarPerformanceCategory.BoneCount,                   stats.boneCount,                    l => l.boneCount);
            Add(MetricKind.PhysBones,          AvatarPerformanceCategory.PhysBoneComponentCount,      stats.physBone?.componentCount,      l => l.physBone.componentCount);
            Add(MetricKind.PhysBoneTransforms, AvatarPerformanceCategory.PhysBoneTransformCount,      stats.physBone?.transformCount,      l => l.physBone.transformCount);
            Add(MetricKind.PhysBoneColliders,  AvatarPerformanceCategory.PhysBoneColliderCount,       stats.physBone?.colliderCount,       l => l.physBone.colliderCount);
            Add(MetricKind.PhysBoneChecks,     AvatarPerformanceCategory.PhysBoneCollisionCheckCount, stats.physBone?.collisionCheckCount, l => l.physBone.collisionCheckCount);
            Add(MetricKind.Contacts,           AvatarPerformanceCategory.ContactCount,                stats.contactCount,                 l => l.contactCount);
            Add(MetricKind.Constraints,        AvatarPerformanceCategory.ConstraintsCount,            stats.constraintsCount,             l => l.constraintsCount);
            Add(MetricKind.Animators,          AvatarPerformanceCategory.AnimatorCount,               stats.animatorCount,                l => l.animatorCount);
            Add(MetricKind.Lights,             AvatarPerformanceCategory.LightCount,                  stats.lightCount,                   l => l.lightCount);
            Add(MetricKind.ParticleSystems,    AvatarPerformanceCategory.ParticleSystemCount,         stats.particleSystemCount,          l => l.particleSystemCount);
            Add(MetricKind.AudioSources,       AvatarPerformanceCategory.AudioSourceCount,            stats.audioSourceCount,             l => l.audioSourceCount);
            Add(MetricKind.Particles,          AvatarPerformanceCategory.ParticleTotalCount,          stats.particleTotalCount,           l => l.particleTotalCount);
            Add(MetricKind.ParticleTriangles,  AvatarPerformanceCategory.ParticleMaxMeshPolyCount,    stats.particleMaxMeshPolyCount,     l => l.particleMaxMeshPolyCount);
            Add(MetricKind.ParticleTrails,     AvatarPerformanceCategory.ParticleTrailsEnabled,       OnOrOff(stats.particleTrailsEnabled),    l => OnOrOff(l.particleTrailsEnabled).Value);
            Add(MetricKind.ParticleCollision,  AvatarPerformanceCategory.ParticleCollisionEnabled,    OnOrOff(stats.particleCollisionEnabled), l => OnOrOff(l.particleCollisionEnabled).Value);
            Add(MetricKind.TrailRenderers,     AvatarPerformanceCategory.TrailRendererCount,          stats.trailRendererCount,           l => l.trailRendererCount);
            Add(MetricKind.LineRenderers,      AvatarPerformanceCategory.LineRendererCount,           stats.lineRendererCount,            l => l.lineRendererCount);
            Add(MetricKind.Cloths,             AvatarPerformanceCategory.ClothCount,                  stats.clothCount,                   l => l.clothCount);
            Add(MetricKind.ClothVertices,      AvatarPerformanceCategory.ClothMaxVertices,            stats.clothMaxVertices,             l => l.clothMaxVertices);
            Add(MetricKind.PhysicsColliders,   AvatarPerformanceCategory.PhysicsColliderCount,        stats.physicsColliderCount,         l => l.physicsColliderCount);
            Add(MetricKind.Rigidbodies,        AvatarPerformanceCategory.PhysicsRigidbodyCount,       stats.physicsRigidbodyCount,        l => l.physicsRigidbodyCount);
            Add(MetricKind.ConstraintDepth,    AvatarPerformanceCategory.ConstraintDepth,             stats.constraintDepth,              l => l.constraintDepth);

            // Every side of the bounds has its own limit, and the one that fits worst decides.
            if (stats.aabb is Bounds bounds)
            {
                int side = Enumerable.Range(0, 3).OrderByDescending(i => levels.Count(l => bounds.size[i] > l.aabb.size[i])).ThenByDescending(i => bounds.size[i]).First();
                Add(MetricKind.Bounds, AvatarPerformanceCategory.AABB, bounds.size[side], l => l.aabb.size[side]);
            }

            // The overall rank is the worst of all categories, so what a later SDK adds is named as well when
            // it costs a rank. The SDK's fields are called like its categories.
            foreach (AvatarPerformanceCategory category in Enum.GetValues(typeof(AvatarPerformanceCategory)))
                if (!withFigure.Contains(category) && RankOf(category) > PerformanceRank.Excellent)
                    report.Metrics.Add(new Metric
                    {
                        Kind = MetricKind.Other, Rank = RankOf(category), SdkName = AvatarPerformanceStats.GetPerformanceCategoryDisplayName(category),
                        Value = typeof(AvatarPerformanceStats).GetField(category.ToString(), BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)
                            ?.GetValue(stats) is int figure ? figure : 0
                    });
            return report;

            double? OnOrOff(bool? on) => on == null ? (double?)null : on.Value ? 1 : 0;
        }

        // ============================================================
        //  What VRChat has
        // ============================================================
        /// <summary>The file VRChat serves for this avatar on the platform Unity is on. Every upload gets a
        /// new address, so a changed one proves that an upload arrived. "" = nothing uploaded yet.</summary>
        public static string ServedFile(VRCAvatar avatar) => avatar.GetLatestAssetUrlForCurrentPlatform() ?? "";

        // ============================================================
        //  VRCApi.UpdateAvatarImage — parameter order varies per version
        // ============================================================
        public static async Task UpdateAvatarImageAsync(string blueprintId, string imagePath, VRCAvatar avatar)
        {
            var m = FindMethod(typeof(VRCApi), "UpdateAvatarImage",
                BindingFlags.Public | BindingFlags.Static, "Thumbnail update");
            if (m == null)
                throw new Exception("This SDK version has no VRCApi.UpdateAvatarImage.");

            var pars = m.GetParameters();
            object[] args = new object[pars.Length];
            for (int i = 0; i < pars.Length; i++)
            {
                var p = pars[i];
                string pn = (p.Name ?? "").ToLowerInvariant();
                if (p.ParameterType == typeof(string) && pn.Contains("id")) args[i] = blueprintId;
                else if (p.ParameterType == typeof(string))                 args[i] = imagePath;
                else if (p.ParameterType == typeof(VRCAvatar))              args[i] = avatar;
                else if (p.HasDefaultValue)                                 args[i] = p.DefaultValue;
                else args[i] = p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null;
            }
            await (Task)m.Invoke(null, args);
        }

        // ============================================================
        //  UnityEditor.AudioUtil.PlayPreviewClip — internal Unity API
        // ============================================================
        public static bool PlayPreviewClip(AudioClip clip)
        {
            var audioUtil = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
            var m = audioUtil == null ? null : FindMethod(audioUtil, "PlayPreviewClip",
                BindingFlags.Static | BindingFlags.Public, "Confirm sound",
                new[] { typeof(AudioClip), typeof(int), typeof(bool) });
            if (m == null) return false;
            try
            {
                m.Invoke(null, new object[] { clip, 0, false });
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[OutfitBatchUploader] Could not play confirm sound: " + ex.Message);
                return false;
            }
        }
    }
}
