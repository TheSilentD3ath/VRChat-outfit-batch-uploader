// ============================================================
//  VRC Outfit Batch Uploader — budget counters (per outfit)
//  (partial class — lives alongside OutfitBatchUploader.cs)
//
//  For each outfit shows, on one line, what will be uploaded WITH
//  that outfit (the outfit's own + its included items + shared body,
//  ignoring EditorOnly and other outfits):
//     ◆ Contacts  — VRC.Dynamics.ContactBase (networked → rank, total/256)
//     ☀ Lights    — Unity Light components (avatars should have 0)
//     ⚙ Params    — expression-parameter memory / 256 (avatar-wide).
//                   If the avatar uses VRCFury, its parameter compressor
//                   handles the limit at build, so it's shown greyed.
//
//  Thresholds are the SDK's own. One scene scan per ~0.5 s buckets
//  contacts and lights by outfit / item / shared.
// ============================================================

using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace ShiroTools
{
    public partial class OutfitBatchUploader
    {
        private const int CONTACT_HARD_LIMIT = 256;   // AvatarValidation.MAX_AVD_CONTACTS_PER_AVATAR

        private double _budgetCacheTime = -10;
        private bool _budgetDirty = true;
        private bool _hasVRCFury;
        private int  _paramCost;
        private int  _paramMax = 256;

        internal void MarkBudgetsDirty() => _budgetDirty = true;

        private (int net, int total) _cShared;
        private readonly Dictionary<GameObject, (int net, int total)> _cOutfit = new Dictionary<GameObject, (int, int)>();
        private readonly Dictionary<string, (int net, int total)> _cItem = new Dictionary<string, (int, int)>();

        private int _lShared;
        private readonly Dictionary<GameObject, int> _lOutfit = new Dictionary<GameObject, int>();
        private readonly Dictionary<string, int> _lItem = new Dictionary<string, int>();

        /// <summary>Event-driven (hierarchyChanged) with a 10 s safety fallback.
        /// Runs synchronously, but only when dirty, only once per GUI pass (Layout
        /// event), and never while the list is gliding — so no mid-scroll hitches.</summary>
        private void RecomputeBudgetsIfStale()
        {
            if (EditorApplication.timeSinceStartup - _budgetCacheTime > 10.0) _budgetDirty = true;
            if (!_budgetDirty) return;
            if (_scrollAnimActive) return;   // defer until the glide ends
            if (Event.current != null && Event.current.type != EventType.Layout) return;
            RecomputeBudgetsNow();
        }

        internal void RecomputeBudgetsNow()
        {
            _budgetDirty = false;
            _budgetCacheTime = EditorApplication.timeSinceStartup;

            _cShared = (0, 0); _cOutfit.Clear(); _cItem.Clear();
            _lShared = 0; _lOutfit.Clear(); _lItem.Clear();
            _hasVRCFury = false;
            if (_avatarRoot == null) return;
            EnsureItemsBuilt();

            Transform outfitsT = _outfitsParent != null ? _outfitsParent.transform : null;
            Transform itemsT   = _itemsParent   != null ? _itemsParent.transform   : null;

            foreach (var comp in _avatarRoot.GetComponentsInChildren<Component>(true))
            {
                if (comp == null) continue;

                if (!_hasVRCFury && IsVRCFury(comp)) _hasVRCFury = true;

                bool isContact = IsContactComponent(comp);
                bool isLight   = comp is Light light && light.lightmapBakeType != LightmapBakeType.Baked;
                if (!isContact && !isLight) continue;

                Transform tr = comp.transform;

                // Where does it live: a specific outfit, a specific item, or shared?
                // Outfit/item roots are temporarily EditorOnly whenever another outfit is active,
                // so assign the bucket before deciding whether this component is truly stripped.
                GameObject outfitGo = null, itemGo = null;
                if (outfitsT != null) { var r = DirectChildUnder(outfitsT, tr); if (r != null) outfitGo = r.gameObject; }
                if (outfitGo == null && itemsT != null) { var r = DirectChildUnder(itemsT, tr); if (r != null) itemGo = r.gameObject; }

                Transform ownerRoot = outfitGo != null ? outfitGo.transform : itemGo != null ? itemGo.transform : null;
                if (ownerRoot != null)
                {
                    if (IsUnderEditorOnlyBelowOwner(tr, ownerRoot)) continue;
                }
                else if (IsUnderEditorOnly(tr)) continue;

                if (isContact)
                {
                    int n = IsContactLocalOnly(comp) ? 0 : 1;
                    if (outfitGo != null)      { _cOutfit.TryGetValue(outfitGo, out var c); _cOutfit[outfitGo] = (c.net + n, c.total + 1); }
                    else if (itemGo != null)   { _cItem.TryGetValue(itemGo.name, out var c); _cItem[itemGo.name] = (c.net + n, c.total + 1); }
                    else                       { _cShared = (_cShared.net + n, _cShared.total + 1); }
                }
                if (isLight)
                {
                    if (outfitGo != null)      { _lOutfit.TryGetValue(outfitGo, out var c); _lOutfit[outfitGo] = c + 1; }
                    else if (itemGo != null)   { _lItem.TryGetValue(itemGo.name, out var c); _lItem[itemGo.name] = c + 1; }
                    else                       { _lShared++; }
                }
            }

            ComputeParamCost();
        }

        private void ContactsFor(OutfitEntry outfit, out int net, out int total)
        {
            net = _cShared.net; total = _cShared.total;
            if (outfit?.Go != null && _cOutfit.TryGetValue(outfit.Go, out var oc)) { net += oc.net; total += oc.total; }
            if (_items != null && outfit != null)
                foreach (var it in _items)
                {
                    if (it.Go == null) continue;
                    if (_cItem.TryGetValue(it.Name, out var ic) && ItemIncludedFor(outfit.Name, it.Name)) { net += ic.net; total += ic.total; }
                }
        }

        /// <summary>One of the lights that <see cref="LightsFor"/> counts, to show in the scene.</summary>
        private GameObject FirstLightOf(OutfitEntry outfit)
        {
            foreach (var light in _avatarRoot.GetComponentsInChildren<Light>(true))
            {
                if (light.lightmapBakeType == LightmapBakeType.Baked) continue;
                var owner = _outfitsParent != null ? DirectChildUnder(_outfitsParent.transform, light.transform) : null;
                if (owner != null && owner.gameObject != outfit.Go) continue;           // another outfit's
                if (owner == null && _itemsParent != null)
                {
                    owner = DirectChildUnder(_itemsParent.transform, light.transform);
                    if (owner != null && !ItemIncludedFor(outfit.Name, owner.name)) continue;
                }
                if (IsUnderEditorOnlyBelowOwner(light.transform, owner != null ? owner : _avatarRoot.transform)) continue;
                return light.gameObject;
            }
            return null;
        }

        private int LightsFor(OutfitEntry outfit)
        {
            int total = _lShared;
            if (outfit?.Go != null && _lOutfit.TryGetValue(outfit.Go, out var oc)) total += oc;
            if (_items != null && outfit != null)
                foreach (var it in _items)
                {
                    if (it.Go == null) continue;
                    if (_lItem.TryGetValue(it.Name, out var ic) && ItemIncludedFor(outfit.Name, it.Name)) total += ic;
                }
            return total;
        }

        /// <summary>Computed during the budget scan (CalcTotalCost is too heavy to run per row per repaint).</summary>
        private void ComputeParamCost()
        {
            _paramCost = 0;
            _paramMax = 256;
            try
            {
                int m = VRCExpressionParameters.MAX_PARAMETER_COST;
                _paramMax = (m > 9999 || m <= 0) ? 256 : m;   // some modified SDKs report a broken value
                var desc = _avatarRoot != null ? _avatarRoot.GetComponent<VRCAvatarDescriptor>() : null;
                var ep = desc != null ? desc.expressionParameters : null;
                if (ep != null) _paramCost = ep.CalcTotalCost();
            }
            catch { /* leave defaults */ }
        }

        private static Transform DirectChildUnder(Transform parent, Transform t)
        {
            Transform cur = t;
            while (cur != null && cur.parent != parent) cur = cur.parent;
            return cur;
        }

        /// <summary>Checks explicitly stripped descendants while ignoring the owner root's
        /// temporary EditorOnly tag, which only reflects the currently active outfit.</summary>
        private static bool IsUnderEditorOnlyBelowOwner(Transform t, Transform ownerRoot)
        {
            for (Transform cur = t; cur != null && cur != ownerRoot; cur = cur.parent)
                if (cur.CompareTag("EditorOnly")) return true;
            return false;
        }

        // ---- type detection (reflection, no hard SDK dependency) ----
        private static bool IsContactComponent(Component c)
        {
            for (Type t = c.GetType(); t != null; t = t.BaseType)
                if (t.Name == "ContactBase") return true;
            return false;
        }

        private static bool IsVRCFury(Component c)
        {
            Type t = c.GetType();
            return t.Name == "VRCFury" || (t.Namespace != null && (t.Namespace == "VF" || t.Namespace.StartsWith("VF.")));
        }

        private static readonly Dictionary<Type, PropertyInfo> _localOnlyCache = new Dictionary<Type, PropertyInfo>();

        private static bool IsContactLocalOnly(Component c)
        {
            Type t = c.GetType();
            if (!_localOnlyCache.TryGetValue(t, out var prop))
            {
                prop = t.GetProperty("IsLocalOnly", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                _localOnlyCache[t] = prop;
            }
            if (prop != null && prop.PropertyType == typeof(bool))
            {
                try { return (bool)prop.GetValue(c); } catch { }
            }
            return false;
        }

        // ============================================================
        //  Display — one line per outfit: Contacts | Lights | Params
        // ============================================================
        private static readonly Color _cGreen  = new Color(0.45f, 0.85f, 0.45f);
        private static readonly Color _cYellow = new Color(0.95f, 0.82f, 0.30f);
        private static readonly Color _cPoor   = new Color(0.82f, 0.55f, 0.32f);
        private static readonly Color _cRed    = new Color(0.95f, 0.45f, 0.45f);
        private static readonly Color _cGray   = new Color(0.62f, 0.62f, 0.62f);

        private void DrawContactCounter(OutfitEntry entry)
        {
            RecomputeBudgetsIfStale();
            EnsureItemsBuilt();

            ContactsFor(entry, out int net, out int total);
            int lights = LightsFor(entry);
            int pCost = _paramCost, pMax = _paramMax;
            bool pc = GetCurrentPlatform() == UploadPlatform.Windows;

            using (new EditorGUILayout.HorizontalScope())
            {
                // --- Contacts ---
                int exc = pc ? 8 : 2, good = pc ? 16 : 4, med = pc ? 24 : 8, poor = pc ? 32 : 16;
                string crank; Color ccol;
                if (net <= good)      { crank = net <= exc ? "Excellent" : "Good"; ccol = _cGreen; }
                else if (net <= poor) { crank = net <= med ? "Medium" : "Poor";    ccol = _cYellow; }
                else                  { crank = "Very Poor";                       ccol = _cPoor; }
                bool overHard = total >= CONTACT_HARD_LIMIT;
                if (overHard) ccol = _cRed;
                ColoredLabel($"◆ Contacts {net} ({crank}) · {total}/{CONTACT_HARD_LIMIT}{(overHard ? " ⚠" : "")}",
                    $"Networked contacts set the rank ({(pc ? "PC" : "Quest")}: Excellent ≤{exc}, Good ≤{good}, Medium ≤{med}, Poor ≤{poor}). " +
                    $"Local-only contacts (e.g. SPS senders) don't count. Hard cap {CONTACT_HARD_LIMIT}.", ccol);

                GUILayout.Space(12);

                // --- Lights ---
                Color lcol = lights == 0 ? _cGreen : (pc && lights == 1 ? _cYellow : _cPoor);
                ColoredLabel($"☀ Lights {lights}",
                    "Avatars should have 0 realtime lights (PC: 1 = Poor, 2+ = Very Poor; Quest: any light = Very Poor).", lcol);

                GUILayout.Space(12);

                // --- Parameters (avatar-wide) ---
                if (_hasVRCFury)
                    ColoredLabel($"⚙ Params {pCost} (VRCFury)",
                        "VRCFury compresses synced parameters at build, so the 256-bit limit is effectively handled. " +
                        "The editor value is the pre-compression cost.", _cGray);
                else
                {
                    Color pcol = pCost >= pMax ? _cRed : (pCost >= pMax * 3 / 4 ? _cYellow : _cGreen);
                    ColoredLabel($"⚙ Params {pCost}/{pMax}",
                        "Expression-parameter memory (avatar-wide). Max 256 bits.", pcol);
                }

                GUILayout.Space(12);

                // --- Texture VRAM (estimate, computed amortized so the UI never hitches) ---
                if (!TryGetVramFor(entry, out var vram))
                    ColoredLabel("▦ VRAM …", "Calculating texture memory…", _cGray);
                else
                {
                    float mib = vram.Total / 1048576f;
                    float bodyMib = vram.Body / 1048576f;
                    float vExc = pc ? 40f : 10f, vGood = pc ? 75f : 18f, vMed = pc ? 110f : 25f, vPoor = pc ? 150f : 40f;
                    string vrank; Color vcol;
                    if (mib <= vGood)      { vrank = mib <= vExc ? "Excellent" : "Good"; vcol = _cGreen; }
                    else if (mib <= vPoor) { vrank = mib <= vMed ? "Medium" : "Poor";    vcol = _cYellow; }
                    else                   { vrank = "Very Poor";                        vcol = _cPoor; }

                    // The body share is called out inline: it is normally the largest part, and the
                    // part the VRAM button reaches least — only through textures the outfit happens
                    // to share with it, unless the body option is switched on.
                    string bodyTag = vram.Body > 0 ? $" · body {bodyMib:0}" : "";
                    ColoredLabel($"▦ VRAM ~{mib:0} MiB ({vrank}){bodyTag}",
                        $"Estimated texture memory of everything uploading with this outfit " +
                        $"({(pc ? "PC" : "Quest")}: Excellent ≤{vExc:0}, Good ≤{vGood:0}, Medium ≤{vMed:0}, Poor ≤{vPoor:0} MiB).\n\n" +
                        $"Breakdown — shared body {bodyMib:0} MiB · this outfit {vram.Outfit / 1048576f:0} MiB · " +
                        $"items {vram.Items / 1048576f:0} MiB. A texture used by several of them is counted once, " +
                        "in the broadest one.\n\n" +
                        "The VRAM button optimizes this outfit and its selected items — including any " +
                        "texture they happen to share with the body, so the body figure can drop too. " +
                        "Textures used ONLY by the body need the body option in Defaults, which is off by " +
                        "default because those textures belong to every outfit.", vcol);
                }

                GUILayout.FlexibleSpace();
            }
        }

        private static void ColoredLabel(string text, string tooltip, Color col)
        {
            var old = GUI.color;
            GUI.color = col;
            GUILayout.Label(new GUIContent(text, tooltip), EditorStyles.miniBoldLabel);
            GUI.color = old;
        }
    }
}
