# Uploading

[Documentation home](Home.md) · [Deutsch](Deutsch.md)

**Release baseline: v3.3.0**

## Per-outfit buttons

The compact card header keeps **Select**, **Ping**, **Upload**, batch inclusion, and the platform summary visible. Expand the card to edit the Blueprint ID and platform targets or access VRAM, thumbnail, blendshape, item, and FaceEmo tools.

- **Select** — activates a single outfit in the scene (sets tags, Blueprint ID, blendshapes, items, FaceEmo) **without** uploading. Great for previewing what would be uploaded. Verify the PipelineManager Blueprint ID before uploading manually from the SDK, especially when selecting an outfit without a stored ID. The automatic clearing fix is documented under Unreleased and is not part of v3.3.0.
- **Upload** — activates + uploads that single outfit (only shown once it has a Blueprint ID).
- **⚡ Express / ⚙ Advanced** — shown when the outfit has no Blueprint ID yet. See [New Outfit Setup](New-Outfit-Setup.md).

## Upload All (guided batch)

Tick **Include in batch** on the outfits you want, then press **Upload All**. Use the **All / None** buttons at the top of the outfit list to toggle every outfit at once.

If some selected outfits aren't set up yet (no Blueprint ID), the tool first walks you through them:

1. A prompt asks: **Express all** / **Ask me per outfit** / **Cancel**.
2. If you chose per outfit, each unconfigured outfit asks: **Express setup** / **Skip** / **Configure…** (a popup with name, description, content tags and thumbnail).
3. Each set-up outfit is created & uploaded on the **current platform**.

Then the already-configured outfits run through the normal platform-grouped batch.

> New outfits are uploaded on the current platform during setup. To also build them for other platforms (Android/iOS), run **Upload All** again — they now have IDs and will be included.

The status line shows e.g. `12 selected — 9 ready, 3 need setup`.

## Cross-platform batching

For each outfit you can tick **Win / And / iOS**. The batch groups outfits by platform and switches the Unity build target as few times as possible (Windows → Android → iOS), starting with whatever platform you're already on.

Progress is shown with a platform-tinted bar (Blue = Windows, Green = Android, Silver = iOS) and per-step sub-progress.

## Domain Reload Survival

Switching the Unity build target forces a **domain reload** (scripts recompile, running code is wiped). The batch queue is stored in `SessionState`, so it **pauses and automatically resumes** after each platform switch / recompile. It also waits for the VRChat SDK builder to re-initialise and for you to be logged in before resuming.

## Safety & convenience

> [!WARNING]
> Back up the scene, verify Blueprint IDs and release status, and review the dry run. Domain reload recovery is not crash recovery. SDK ownership confirmation remains your responsibility.

- **Ownership confirmation** is asked once up front (not per outfit mid-batch).
- The SDK's **copyright/ownership dialog** for new-avatar uploads is auto-confirmed (best-effort; you still confirm once in the tool).
- **Login & platform checks** run before building to avoid mid-batch failures.
- A **sound** plays when the whole queue is done (toggle: "🔔 Sound when done").
- **Validation errors** on one outfit are logged and skipped; the summary at the end lists what was skipped so you can fix and re-upload those.
- Blendshape values are **restored** to their original state after the batch.
- If an outfit disappears after the queue is created, it is recorded as failed rather than counted as a successful upload.
- Queue and resume state are cleaned up after completion or cancellation.

## What changes after v3.3.0

> Unreleased — not part of v3.3.0 and not yet tested inside Unity. See the *Unreleased* section of the changelog.

**The SDK panel can stay closed.** Batch and Express use the login the SDK has stored. Only signing in for the first time needs the panel. You can open and close it at any time, also during a batch.

**You answer the SDK's question about upload rights yourself.** The SDK asks it once per avatar and Unity session. A batch collects all questions before the first upload and then runs on its own. If you answer no, that outfit is not uploaded. v3.3.0 confirmed this question for you; that option is gone.

**"Uploaded" means that VRChat has the new file.** The SDK can report success although nothing new arrived, for example after a time-out. The tool therefore asks VRChat after every upload. Each one ends with one of these results:

| Result | Meaning | What you can do |
| --- | --- | --- |
| Uploaded | VRChat serves the new version. | |
| Failed | The new version did not arrive. The reason is shown. | Correct it, then **Retry failed** |
| Blocked by checks | The SDK's validation stopped it. Its own text is shown. | Correct it, then **Retry failed** |
| Rights not confirmed | The SDK's question was answered with no. | **Retry failed** asks again |
| Cancelled | The batch was stopped before this upload was through. | **Retry failed** |
| Not confirmed | Nobody knows whether the new version arrived. | Look at the avatar on VRChat first |

An upload that is not confirmed is never repeated automatically and is not part of **Retry failed**. The same applies when Unity reloads its scripts while a file is being sent: the tool then looks on VRChat instead of sending it again.

**A batch can go on without you.** After an error from the SDK or the network it normally asks whether to go on, and waits. Tick **Go on after errors** below *Batch Upload* if you leave it alone:

- The next outfit gets its turn without a question. What failed is in the summary and in **Retry failed**.
- If VRChat does not answer before a build, the upload waits and asks again every minute, up to 60 times. A short outage then costs a few minutes instead of the rest of the queue.
- An upload that was already being sent is never repeated.
- The questions about your rights come at the start and still need you. After a no, the batch still asks whether to go on.

You can tick it while a batch runs. It does not keep Windows from going to sleep, and a sleeping computer uploads nothing.

**A batch stays with its avatar.** The avatar cannot be changed in the window while a batch runs. At the end the scene goes back to the outfit that was active before.

## Upload log and timing

> Unreleased — not part of v3.3.0. See the *Unreleased* section of the changelog.

Every upload is recorded in `ProjectSettings/ShiroOutfit_upload.log`. The **Log** button next to **Dry run** opens it.

Every line has the time and `OK`, `FAIL`, `SKIP` (blocked, declined or cancelled), `CHECK` (not confirmed, please look on VRChat) or `WAIT` (VRChat did not answer, the upload waits). Each confirmed batch upload also writes a `TIME` line showing where its time went:

| Phase | What it covers |
| --- | --- |
| `activate` | switching outfit, items, blendshapes and FaceEmo |
| `save` | saving the scene and assets before the build |
| `fetch` | reading the avatar record from VRChat |
| `build` | the SDK processing the avatar and packing its file |
| `upload` | the SDK sending the file |
| `sdk other` | the SDK's checks before the build and its refresh afterwards |
| `check` | asking VRChat whether the new version arrived |
| `tool wait` | this tool's own fixed pauses |

`file` is the size of the uploaded avatar file. A platform switch gets its own `TIME` line. When the batch ends, a summary with the average and share of each phase is written to the log and the Unity Console, and one line of it appears in the status box.

`build` and `upload` come from events the VRChat SDK sends. If the SDK does not send one, the phase is shown as `?` and its time is counted under `sdk other`. Express uploads of new avatars are not measured.

## Blueprint IDs from your account

> The buttons exist in v3.3.0 but never returned avatars there. They work from the *Unreleased* version on.

Instead of pasting an `avtr_…` ID you can take it from your VRChat account:

- **▾** next to an outfit's Blueprint ID field lists your avatars; picking one assigns its ID to that outfit.
- **☁ IDs** in the top bar fetches your avatars and offers to assign IDs to all outfits that have none yet, matched by name (the outfit's name, or the name your Express template would give it). Nothing is assigned before you confirm the list.

Only avatars that belong to the logged-in account are ever offered.
