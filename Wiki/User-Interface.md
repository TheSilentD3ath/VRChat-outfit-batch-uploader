# Interface

[Documentation home](Home.md) · [Deutsch](Deutsch.md)

**Release baseline: v3.3.0**

v3.3 organizes the window around the work you are doing instead of placing every control on one long page.

## Outfits

The main workspace shows every detected outfit as a compact card.

Always visible:

- outfit name and active/stored state,
- batch inclusion,
- platform summary,
- **Select**, **Ping**, and **Upload**,
- Contacts, Lights, Parameters, and estimated VRAM.

Expand the card to edit its Blueprint ID and platform targets or open the secondary tools: VRAM optimization, thumbnail update, blendshape overrides, item selection, and FaceEmo assignment.

Performance warnings use a restrained warning color so the list remains readable. Hard limits, invalid IDs, and genuine blockers remain red.

## New Outfit

This workspace filters the list to outfits without a Blueprint ID. Their **Express** and **Advanced** first-upload actions remain visible even while the rest of the card is collapsed.

## Defaults

Shared settings have their own scrollable workspace:

- avatar name, description, release, and content-warning defaults,
- thumbnail source and background,
- SDK-fix and consent behavior,
- texture/VRAM optimization,
- item defaults,
- project-data export and import.

## Batch footer

The batch summary, dry run, sound option, progress, cancellation, and main upload action stay below the scrolling list. They no longer move out of reach below the defaults page.

*Unreleased:* with **Go on after errors** next to the sound option, a batch does not stop to ask you. See [What changes after v3.3.0](Uploading.md#what-changes-after-v330).

## New view (preview)

> Unreleased — not part of v3.3.0. Tried in Unity so far with the dark skin, in English and in a wide window. See the *Unreleased* section of the changelog.

**New view** at the top right opens a first version of the next interface, in English or German. It works on the same outfits, settings and queue. **⋯ → Classic view** leads back.

- **Check before you upload.** The SDK's own checks run for one outfit or for all queued ones. A problem names its object and offers **Select object**, and **Fix…** where the SDK has a correction. You see what the correction changes and whether Undo can take it back before it runs. The outfit is checked again afterwards. Some of the checks look at the whole avatar, including outfits that are switched off. The view says so, because one correction then clears them all.
- **Performance.** The SDK's figures, what holds the rank back, and the limit for the next better one.
- **Batch review.** What would fail, what deserves a look, and which uploads are new avatars or updates.
- **Sharky.** The shark in the header shows how the selected outfit or the batch is doing. The line beside it says the same in words, and a click leads to the place in question.

**Uploads in the new view are only simulated.** The last button plays through the queue without building or sending anything. Real uploads are in the classic view, and so are Express and Advanced, Base Version, blendshapes, FaceEmo, thumbnails and texture optimization.

A check switches the scene to the outfit and back again afterwards. Results count as out of date as soon as the avatar or an asset changes. A change that another tool makes without Unity's Undo can go unnoticed. The SDK checks every avatar again when it builds it.

## Tips

- Keep most cards collapsed while selecting the batch.
- Expand only the outfit you are configuring.
- Use **New Outfit** when adding fresh uploads and **Defaults** only when changing the shared Express workflow.
