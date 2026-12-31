# Changelog

All notable changes to the VRC Outfit Batch Uploader are documented here.
Format follows [Keep a Changelog](https://keepachangelog.com/). Detailed release notes for each version are on the [GitHub Releases page](https://github.com/TheSilentD3ath/VRChat-outfit-batch-uploader/releases).

## [Unreleased]

Not released. Parts marked with ° were tried in Unity in November, before the changes to the upload. The new view was tried in Unity on 31 December, with simulated uploads. Everything else has only been compiled and tested outside of Unity.

### Added
- ° First-run guide for new users: a card in the window walks through choosing the avatar, creating the Outfits and Items objects (one click, undoable), adding the first outfit and connecting it to VRChat. Steps tick themselves off as you work; skippable, and the **?** in the header brings it back. People who have used the tool before never see it.
- One-time tips next to Items, Batch Upload and the VRAM counter, for new users after the guide.
- ° Outfit variants: upload the same outfit several times with different items, each as its own avatar with its own Blueprint ID (`Outfit – Variant`). Variants share blendshapes, FaceEmo and platforms with their outfit; the dry run warns when renaming an outfit hides its variants.
- VRAM counter splits body, outfit and items; texture optimization can optionally include the shared body textures (off by default, always confirmed).
- Dry run warns when two avatars in the scene share a name (their settings would overwrite each other).
- Upload timing: every confirmed batch upload writes a `TIME` line to the upload log showing how long activating, saving, building, uploading and confirming took and how large the file was; a batch ends with a summary of where the time went. A **Log** button next to Dry run opens the upload log.
- **Go on after errors:** a setting below Batch Upload for batches nobody watches, off by default. After an error from the SDK or the network, the next outfit gets its turn without a question. If VRChat does not answer, the upload waits and asks again every minute, up to 60 times. An upload that was already being sent is never repeated, and the question about upload rights still needs you.
- **New view (preview):** a first version of the next interface, in English and German, with Sharky as its status indicator. It runs the SDK's own checks before an upload, names the affected object, says when a problem concerns every outfit, offers the SDK's corrections with their scope, shows what holds the performance rank back, and reviews a batch before it starts. Uploads in it are only simulated. The classic view stays the default and does the real ones.
- Tests for the upload rules and checks for the new view that run without opening Unity (`tools/`, `Tests~/`).

### Changed
- Batch and Express work with the VRChat SDK panel closed. Only signing in for the first time needs it. A panel you open stays yours, also during a batch.
- The SDK's question about upload rights is always answered by you. A batch asks for all avatars before the first upload; a no means that outfit is not uploaded.
- "Uploaded" now means that VRChat serves the new file. The tool asks after every upload and shows what it cannot find out as **Not confirmed**. Such an upload is never repeated automatically.
- Uploads that the SDK's validation stops name its reasons, not only "Avatar validation failed".
- When a batch ends, the scene goes back to the outfit that was active before.
- A missing Blueprint ID is a note in the dry run, not a problem: Express can create the avatar.
- The plugin is an assembly of its own (`ShiroTools.OutfitBatchUploader.Editor`). Other scripts in the project no longer cause it to be compiled again. It compiles with every VRChat SDK from 3.8.0 to 3.10.7; v3.3.0 needs 3.8.1 or newer.

### Removed
- **Auto-confirm copyright dialog**: the question is yours to answer.
- **Auto-accept SDK fixes**: it looked for the SDK's corrections in the wrong place and never applied any.

### Fixed
- An upload that never arrived could be logged as `OK`, because the SDK reports success after a time-out while sending.
- A script reload while a file was being sent could send it a second time. Express could create a second avatar in that case.
- Selecting another avatar during a batch made it go on with that avatar's outfits. The avatar is now locked while a batch runs.
- Cancelling a batch showed "0/0 uploads finished" instead of what had been uploaded.
- While waiting for the SDK after a script reload, the Console filled with errors.
- A batch that came back from a platform switch while VRChat was not reachable said that nobody was signed in. It now asks again every minute.
- Express reported success when no new avatar had been created.
- Closing the VRChat SDK panel during an Express upload cancelled the upload.
- **☁ IDs** and the **▾** avatar picker never returned any avatars: they relied on an SDK function that does not exist in any SDK version. They now load the account's avatars through the SDK's public request API, and only ever offer avatars the logged-in account owns.
- Closing the window cancels a running batch; docking or a domain reload no longer breaks it.
- Express quiet mode survives a domain reload.
- Text fields for outfits parent, items parent, Blueprint ID and base version no longer save and rebuild on every keystroke.
- Switching avatars clears the previous avatar's drafts and cached values.
- Texture memory leak in the outfit list background; faster texture scanning.
- ° **Select** on an outfit or variant without a Blueprint ID left the previously active outfit's ID on the avatar, so an upload from the VRChat SDK window overwrote that other avatar. The ID is now cleared in that case (undoable; an ID no outfit uses is written to the Console). The Base Version row stays available while the avatar has no ID.
- Upload errors whose text merely contains "rig" (as in "copyright" or "right") are no longer mistaken for avatar validation errors and skipped without asking.

## [3.3.0] — 2026-08-23 — UI & Backend Optimization

### Changed
- Three dedicated workspaces: Outfits, New Outfit, and Defaults; compact outfit cards with expandable details; fixed batch footer.
- Performance warnings (Very Poor Contacts/Lights/VRAM) use a quieter orange; red reserved for hard limits and blockers.

### Fixed
- Managed blendshapes reset before target overrides (no leaking between outfits); skin-renderer validated on avatar switch.
- Missing outfits in an active queue count as failures, not successes; session queue cleaned up after finish/cancel.
- Platform switches abort cleanly when Unity rejects the build target.
- Contact/light budgets correct for inactive outfits and selected items; baked lights no longer counted; nested EditorOnly subtrees respected.
- Project/version JSON written atomically with `.bak` recovery; damaged main files recover from backup on load.
- Express stores its resume state before potential domain reloads; thumbnail prepared before clearing the Blueprint ID; only plugin-created temp thumbnails are deleted.
- Texture optimizer always clears the progress bar and reports failed VRAM estimates.

## [3.2.0] — 2026-08-23 — Selected-item VRAM optimization

### Added
- Texture optimization (manual VRAM button and Express step) can optionally include the textures of items selected for an outfit. Opt-in (default off); shared textures deduplicated in one plan.

## [3.1.0] — 2026-07-11 — Update-proof settings, retry, validation & fixes

### Added
- Settings moved from EditorPrefs to `ProjectSettings/ShiroOutfit_data.json` (survives plugin updates; legacy values migrated automatically).
- Retry failed uploads button; Blueprint ID live validation; version-stamp mode (replace description / append v… line).
- Scene-view thumbnail source with preview window; Dry run report; upload log at `ProjectSettings/ShiroOutfit_upload.log` (~1 MB rotation).
- Fetch Blueprint IDs from VRChat (cloud button + per-outfit picker, via reflection); last-upload timestamps per platform.
- Thumbnail-only update for existing outfits; VRAM counter in the budget row; Quest shader check in the dry run; settings export/import bundle; taskbar flash on batch finish (Windows).

### Fixed
- Auto-consent loads before resume after a domain reload; no dead update-callbacks when closing the window mid-resume.
- JSON serialization for queue and blendshape snapshots (names with `|`/`:`/`;` no longer corrupt state); cancellation tokens disposed; main PipelineManager found anywhere under the avatar.
- DPS auto-detection matches "dps" only as a whole word (no more "HandPSprite" false positives), with the triggering object logged.

## [3.0.0] — 2026 — Outfit Setup, Items, FaceEmo, Budgets & Guided Upload

### Added
- Express / Advanced first-time setup for new outfits (clear blueprint, apply defaults, thumbnail, SDK auto-fixes, upload, write ID back).
- Guided "Upload All" for mixed new/existing selections; per-outfit Items (accessories); per-outfit FaceEmo via capture + tag-swap.
- Texture/VRAM optimizer (BC7/DXT1 + resolution cap, Thry-style recommendations); live budget counters (Contacts, Lights, Params, VRCFury-aware); SPS/DPS auto-tagging.
- All/None batch selection; search + scrolling on long lists; automatic copyright-dialog confirmation; confirm sound found by name regardless of install folder.
