# Installation

[Documentation home](Home.md) · [Deutsch](Deutsch.md)

**Release baseline: v3.3.0**

## Requirements

- **Unity 2022.x** (tested on 2022.3.x)
- **VRChat Avatar SDK** (`com.vrchat.avatars`) 3.8.1 or newer, installed via the VRChat Creator Companion

## Install

1. Back up your avatar project. Import the [published v3.3.0 Unity package](https://github.com/TheSilentD3ath/VRChat-outfit-batch-uploader/releases/tag/3.3.0), or copy the folder containing `Editor` into your project's `Assets` folder. Avoid duplicate installations.
2. Unity compiles the scripts automatically.
3. Open the window via **Tools → Shiro → Outfit Batch Uploader**.

The folder name doesn't matter — the tool finds its own assets (e.g. the completion sound) by name, so you can rename or move the install folder freely.

## Optional integrations (none are required)

The tool references no third-party types directly, so it compiles and runs without any of these. The related features simply activate when the package is present:

| Package | Enables |
|---|---|
| **VRCFury** | SPS/DPS auto-tag detection; VRCFury-aware Parameters counter |
| **FaceEmo** | The per-outfit FaceEmo capture workflow |
| **Modular Avatar** | Required by FaceEmo to merge captured face menus at build |
| **Thry's Avatar Performance Tools** | Not needed — the VRAM optimizer reimplements its recommendations |

## Updating

Back up your scene and both `ProjectSettings/ShiroOutfit_data.json` and `ProjectSettings/ShiroOutfit_versions.json` before updating. Import the new package into the existing installation. Per-outfit data and versions live in those JSON files (with `.bak` recovery); global defaults remain in EditorPrefs. SessionState holds transient queue state. Install platform build modules as needed. Releases are currently paused during the reliability refactor.

## License

MIT.
