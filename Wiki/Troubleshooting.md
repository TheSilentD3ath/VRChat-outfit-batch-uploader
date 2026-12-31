# Troubleshooting

[Documentation home](Home.md) · [Deutsch](Deutsch.md)

**Release baseline: v3.3.0**

### "VRC SDK builder not available" / "Not logged in"
Open the **VRChat SDK Control Panel** (VRChat SDK → Show Control Panel) and **log in**. Keep it open while uploading and during Express setup.

*Unreleased:* once you have signed in, the panel can stay closed.

### The SDK copyright/ownership dialog still pops up
Auto-confirm is best-effort and needs the **SDK Control Panel open**. If it can't click the dialog, just click **OK** yourself — the upload continues. (For brand-new avatars VRChat reserves the ID mid-upload, so this dialog can't be pre-agreed like the batch one.)

*Unreleased:* this is intended. The tool no longer answers the question for you. See [What changes after v3.3.0](Uploading.md#what-changes-after-v330).

### Express / "accept SDK fixes" didn't apply the fixes
This option never worked: it looks for the SDK's corrections in the wrong place. Apply the suggested fixes manually in the SDK panel "Review Any Alerts" section, then upload.

*Unreleased:* the option is gone. The [new view](User-Interface.md#new-view-preview) offers the SDK's corrections one by one instead.

### A new outfit didn't get its other-platform builds
Express uploads on the **current platform** only. Run **Upload All** again — the outfit now has a Blueprint ID and will be included for its other ticked platforms.

### My facial expressions are wrong / doubled
You likely have an **uncaptured `FaceEmoPrefab`** (it merges onto every outfit), or two outfits' FaceEmo objects are both `Untagged`. Open the outfit's [FaceEmo](FaceEmo.md) foldout — it warns about a stray prefab. Capture it for the right outfit or delete it, then **Select** the outfit to re-apply tags.

### The Parameters counter looks too high
If the avatar uses **VRCFury**, the shown value is **pre-compression** (marked "(VRCFury)"); VRCFury shrinks synced parameters at build, so the real synced cost is lower. See [Budget counters](Budget-Counters.md).

### Contacts count seems off vs. the SDK
The counter shows **networked** contacts for the rank (local-only contacts, e.g. SPS senders, are excluded) and `total/256` for the hard cap. It reflects the **currently active** outfit — press **Select** to refresh for a specific outfit.

### Texture optimization changed a texture I didn't want
Import-setting changes are **not undo-able** and are **per-asset** (shared textures affect every outfit). Re-set the texture's import settings manually if needed. Turn off "Optimize during Express" if you don't want it automatic.

### A batch stopped after switching platform
Platform switches cause a domain reload; the queue resumes automatically once Unity finishes compiling and the SDK builder is ready. If it seems stuck, make sure you're **logged in** — it waits for login before resuming.

### One outfit was skipped during batch
Validation errors (rig/humanoid/bones, etc.) on a single outfit are logged and skipped so the rest continue. The end-of-batch summary lists skipped outfits — fix those and upload them separately. v3.3.0 often only says "Avatar validation failed". **Select** the outfit and open the SDK panel's Builder tab to see the reason.

*Unreleased:* the summary and the log name the SDK's reasons.

### Every outfit is blocked by too many "global PhysBone colliders"
Since version 3.10.4, the SDK allows four global colliders per avatar. It counts the whole avatar, including outfits and items that are switched off, so one correction is enough for all of them. Turn off **Global Collision** on the PhysBone colliders that do not need it.

### "VRChat does not answer"
*Unreleased.* There is no connection, or VRChat has a problem of its own. With **Go on after errors** ticked, the upload waits and goes on by itself. See [What changes after v3.3.0](Uploading.md#what-changes-after-v330).

### An upload is "Not confirmed"
*Unreleased.* The tool could not find out whether the new version arrived on VRChat. Look at the avatar on VRChat or in the SDK's Content Manager. If it is still the old version, use **Not confirmed…** below the batch button to upload it again.

### Check results stay "up to date" although something changed
*Unreleased.* The new view notices changes through Unity's Undo system, imported assets and the number of parts. A tool that changes the avatar without telling Unity can slip through. Press **Recheck**. The SDK checks again during every build anyway.

### An outfit has no picture, or a magenta one
*Unreleased.* The new view shows the pictures Unity makes of prefabs. An outfit without a prefab of its own gets a hanger instead. Magenta means that the prefab's shader or material is missing. What counts for the upload is how the outfit looks in the scene.

### Settings disappeared
Outfit configuration is stored in `ProjectSettings/ShiroOutfit_data.json`, versions in `ProjectSettings/ShiroOutfit_versions.json`; both retain `.bak` copies. Global defaults are stored in EditorPrefs. Back up these files before recovery; do not overwrite a working backup. If an ID is wrong, stop uploading and verify the intended avatar in the SDK. For bug reports include the tool, Unity and SDK versions, reproduction steps and sanitized Console output or `ProjectSettings/ShiroOutfit_upload.log`. Never publish credentials, private assets or personal avatar IDs.
