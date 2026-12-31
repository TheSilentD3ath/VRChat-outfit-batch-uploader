# The v4 prototype against the design brief

State of 31 December 2026, after the first test in Unity. The brief is in
`AGENTS.md` ("v4 design brief"), the concepts are `outfits.png` and
`performance.png`.

## In short

- **The first milestone works in Unity.** Select an outfit, check it, find the
  problem, correct it, check again, review the batch. The maintainer recorded it
  in a real project with 46 outfits. The upload at the end is played through,
  nothing is built or sent.
- **Unity has shown one side of it so far:** dark skin, English, a wide window, the
  mouse. The light skin, German, narrow windows and the keyboard have only been
  tested outside of Unity.
- **The first contact found a crash and three layout faults.** They are corrected,
  and the corrections have not been in Unity yet.
- **It does not replace the classic view yet.** Both work on the same outfits,
  the same queue and the same files, so switching between them loses nothing.
  What is missing is listed [below](#what-only-the-classic-view-can-do).

| Dark | Light |
| --- | --- |
| ![Prototype, dark](prototype-outfits.png) | ![Prototype, light](prototype-performance.png) |

These pictures come from the test setup, not from Unity. All outfits, checks and
figures in them are sample data.

## How far the evidence goes

| | What | How |
| --- | --- | --- |
| **Demonstrated in Unity** | The package compiles, the style sheet is found on Windows, preview pictures appear without their background | Screen recording of 31 December, package `4e7a6e2`, SDK 3.10.6 |
| | The SDK's checks run from the view, 3 to 4 seconds per outfit. Sharky leads to the problem, "Select object" selects it | The same |
| | An edit in the Inspector makes the results old, a new check clears them, a blocked batch does not start | The same |
| **Demonstrated outside Unity** | The plugin compiles without errors or warnings against all twelve stable SDK versions from 3.8.0 to 3.10.7 | `tools/compile-check.py`, real Unity and SDK assemblies |
| | The rules for upload, verdict, status, checks and texts: 91 tests | `tools/run-tests.py`, the real code |
| | Every line of the style sheet is accepted: 371 rules, 976 properties | `tools/view-check.py style`, Unity's own parser and validator |
| **Simulated** | 36 workflows with 235 expectations | `tools/view-check.py flows` |
| | Contrast in 8,082 places, both skins | `tools/view-check.py contrast` |
| **Not verified** | The SDK's own corrections ("Fix…"), the embedded Defaults page, a script reload with the view open, scaling above 100 % | Read and compiled only |

"Simulated" means: the view's own C# code runs, but the UI Toolkit classes below
it are a small stand-in written after Unity's source, and Chromium does the
layout and the drawing. That is good for finding wrong logic, lost focus, cut
off text and weak colours. It says little about docking and timing. Text, signs
and Sharky look the same in the recording as in the test setup.

## The acceptance list

| The brief asks for | Result | Evidence |
| --- | --- | --- |
| Variant → validation → problem → fix → recheck | Works | Workflow, once with mouse, once with keyboard |
| Both skins | Works | Lowest contrast: text 5.33 dark, 4.64 light (4.5 needed); signs and borders 3.93 dark, 3.49 light (3 needed) |
| English and German | Works | No text cut off, touching another one or outside its page, in 17 scenes at 9 window sizes. Long names end in "…" and have a tooltip |
| Keyboard only | Works | Every stop of the Tab key is in sight at 6 window sizes, also the question before a fix |
| Reduced motion | Works | Static mode. It follows Windows' setting at first and can be switched in the menu |
| Long names, empty project, no pictures, many variants | Works | Scenes of their own: 40 outfits, 16 variants of one outfit, 4 kinds of unfinished setup |
| Narrow and wide docking | Works | 440 × 340 to 1600 × 700. Selection, scroll position, filter, focus and unfinished input survive |
| High DPI | Partly | All signs are drawn as shapes. The preview pictures have only 128 pixels and look soft |
| Domain reload | Simulated | A new view with the saved state shows the same page, selection, search, input and scroll position |
| Cancel and partial failure | Works | Cancelled, blocked, unclear and declined uploads each have their own words. What succeeded stays in the list |
| No Blueprint ID or old result of another variant | Works | Checked for ID, input, results and corrections. The window's side is only read, not tested |
| Idle window does nothing | Works | Nothing planned, nothing drawn again. Unity gives up after 10 layout passes, the view needs 5 at most |

## What the evaluation found and what was corrected

- An upload without a known progress showed a full, paler bar and looked done.
  It now shows dashes.
- Every way back started at the first outfit again, because Unity moves hidden
  scroll views to the top. Positions are kept now, and a window of another size
  keeps the outfit in view that was looked at.
- Low windows and outfits with many variants pushed the checks out of reach.
  The upper part scrolls along there now.
- 73 of 374 distances were beside the grid of 4, 8, 12, 16, 24 and 32. The 30
  that remain make up for a border, the scroll bar or the shape of a sign.

The recording from Unity added:

- Cutting out a preview could divide by zero. That outfit then had no picture.
- The number of variants touched the status on narrow cards.
- "Review batch" had a horizontal scroll bar for a margin nobody sees.
- Some performance ratings had no figure. All of them have one now.
- Twelve of the SDK's checks also look at outfits that are switched off, so the same
  problem appears everywhere. The view now says so.

## On purpose different from the concepts

**More than the concepts show**

- A sign and a word for every status, not a coloured dot. The brief asks for
  text and a distinct symbol.
- Variants stand as buttons below the outfit's name, so they can be compared
  without a detour. A tick beside it puts exactly this variant into the batch.
- A card is ticked partly when only some of its variants are in the batch.
- "New" marks a first upload, a target the outfit that is shown in the scene.
- A list instead of pictures, one line per variant.
- Performance shows the overall rank, what holds it back and the next limit.

**Less than the concepts show**

- "Reduce triangles" is no switch. It says that no compatible tool is connected.
- No "Armature links" and "Clothing toggles" among the outfit checks. They
  belong to the Add Outfit workflow. Checked today are the Blueprint ID, names,
  platforms, contacts, lights, blendshapes, materials for Android and iOS,
  FaceEmo and variants. Everything else comes from the SDK.
- One figure per metric, called "Estimated". An arrow to a second one would need
  the reduction above.

**Different**

- The SDK's message appears in its own words, English only, with "Select object"
  and "Fix…". The fix first says what it changes and whether Undo can bring it
  back.
- While a batch runs, Sharky shows the batch, even if the selected outfit has a
  problem. The brief puts blocking issues first. But a blocked outfit cannot be
  in a running batch, so its problem can wait.
- Sharky has two more states than the brief: the pause between two uploads, and
  "not confirmed" when nobody can say whether an upload arrived.
- "Poor" and "Very Poor" use the sign for warnings, not for errors, because they
  do not stop an upload.
- Page title 24 px and outfit name 22 px instead of 20 px, as in the pictures.
- Borders of inputs are stronger than in the pictures. Theirs are below 3:1.
- The start button takes the place of "Review batch" and is held back for half
  a second, so a double click starts nothing.

## Not there yet

| The brief asks for | State |
| --- | --- |
| Add Outfit with armature links, missing bones and toggles | Roadmap. The view explains where the prefab has to go and shows the folder |
| Triangle reduction | Roadmap. A provider has to be evaluated first, also its licence |
| Diagnostics with preview and redaction | Roadmap. The menu opens the local log, nothing is sent |
| Figures measured after the build | Open. The SDK's figures come from the scene, other tools can still change them during the build |
| Monospace for IDs | Open. Unity ships a suitable font, whether a style sheet finds it has to be tried in the editor |
| Real uploads from the new view | On purpose missing. "Start" plays through, the real start is in the classic view |

## What only the classic view can do

Real uploads, Express and Advanced, onboarding, Base Version, blendshapes,
FaceEmo, thumbnails and texture optimization. The new view names what is missing
and opens the classic one at the same outfit.

What the new view adds: the SDK's checks can run before the batch, for one
outfit or all of them. Its corrections can be used from there, and results that
an edit made old are marked. In 3.3.0 a batch only said "Avatar validation
failed" and gave no reason.

## To look at first in Unity

Points 4 and 5 of the first list are settled by the recording. What is left:

1. The light skin, German, and 125 % or 150 % scaling.
2. Preview pictures: five outfits without one should have it now. Outfits without a
   prefab of their own keep the hanger.
3. Drag the window from wide to narrow and low. Does the outfit stay in view?
4. "Fix…" on a warning whose correction can be undone.
5. Let Unity recompile while something is typed in and the list is scrolled.
6. Leave the window open for a minute: no errors, no load.

After that: real uploads from the new view, then the settings that are missing,
and only then a decision whether it becomes the default.

## Checking it again

```
python3 tools/compile-check.py --unity <Editor/Data> --project <UnityProject>
python3 tools/run-tests.py     --unity <Editor/Data>
python3 tools/view-check.py    --unity <Editor/Data>
python3 tools/view-check.py    --unity <Editor/Data> --shots <folder>
```

The last one draws the view in all its states, the two pictures above included.
