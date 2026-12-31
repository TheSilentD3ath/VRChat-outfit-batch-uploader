# New Outfit Setup (Express / Advanced)

[Documentation home](Home.md) · [Deutsch](Deutsch.md)

**Release baseline: v3.3.0**

Any outfit **without a Blueprint ID** is treated as new and shows inline **⚡ Express setup** and **⚙ Advanced** buttons in its row.

## ⚡ Express setup (one click)

Express does the whole first-time dance automatically:

1. **Activates** the outfit (this outfit `Untagged`, others `EditorOnly`) so what's measured/uploaded matches reality.
2. *(optional)* **Optimizes textures** — see [Texture / VRAM optimization](VRAM-Optimization.md).
3. **Clears** the `PipelineManager` blueprint ID so the SDK registers a brand-new avatar.
4. *(optional)* **Accepts the SDK's proposed auto-fixes** — this never worked in v3.3.0, see the [notes](#notes).
5. **Captures a thumbnail** — scene camera with a solid filled background, or a default image.
6. **Builds + uploads** the new avatar with your default name, description, tags and release status.
7. **Writes the new Blueprint ID back** into the tool — no copy-pasting.

The SDK copyright dialog is auto-confirmed during this (you still confirm once in the tool).

## ⚙ Advanced

Same flow, but opens a panel to review/override **name, description, content tags, release status and thumbnail** for that one outfit before uploading.

## Defaults

Configured once in the dedicated **Defaults** tab (saved in EditorPrefs) and applied by Express:

- **Avatar name template** & **Description template** — support `{outfit}` and `{avatar}` tokens.
- **Release status** — `private` or `public`.
- **Content warnings** — the five VRChat tags: Sexually Suggestive, Adult Language and Themes, Graphic Violence, Excessive Gore, Extreme Horror.
- **Auto-detect SPS/DPS** — if VRChat SPS (VRCFury Haptic Plug/Socket) or DPS markers that will actually upload are found, the **Sexually Suggestive** tag is added automatically. It ignores components under `EditorOnly` or inside other outfits. Turn off to use only your default tag set.
- **Thumbnail** — a fixed default image, or auto-capture from a scene camera against a solid background colour.
- **Auto-accept SDK fixes** — has no effect, see the [notes](#notes).
- **Auto-confirm copyright dialog** — auto-clicks the SDK's ownership modal during creation.
- Plus the **Items defaults** and **Texture optimization** settings (see those pages).

## Notes

- Keep the **VRChat SDK Control Panel open and logged in** while using Express.
- If an auto-fix triggers a script recompile / domain reload, the upload **resumes automatically** when the editor settles.
- Express uploads on the **current platform**. For other platforms, run [Uploading](Uploading.md) → Upload All again afterward.
- **Auto-accept SDK fixes** looks for the SDK's corrections in the wrong place and never applies any. Apply them in the SDK panel's Builder tab.

### After v3.3.0

> Unreleased — not part of v3.3.0 and not yet tested inside Unity. See the *Unreleased* section of the changelog.

- The SDK panel can stay closed once you have signed in.
- You answer the SDK's question about upload rights yourself. **Auto-confirm copyright dialog** is gone, and so is **Auto-accept SDK fixes**.
- A new avatar counts as created when VRChat has its file, not when the SDK says so. If that cannot be found out, the outfit keeps its new ID and you are asked to look on VRChat.
- If the upload of a new avatar fails, VRChat may keep an empty avatar. The tool names its ID, so you can delete it there. Express then starts over with a new one.
