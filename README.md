# VRC Outfit Batch Uploader

**One avatar project. Multiple outfits. One controlled upload workflow.**

An open-source Unity Editor tool for VRChat creators who maintain multiple outfits on a shared avatar base and publish each outfit as a separate avatar. Configure your outfits once, reuse your shared assets, and batch repetitive build and upload operations across supported platforms.

**Unity 2022.3.x · VRChat Avatars SDK · Windows / Android / iOS · MIT**

[Download v3.3.0](https://github.com/TheSilentD3ath/VRChat-outfit-batch-uploader/releases/tag/3.3.0) · [Documentation](Wiki/Home.md) · [Deutsch](Wiki/Deutsch.md) · [Changelog](CHANGELOG.md) · [Report an issue](https://github.com/TheSilentD3ath/VRChat-outfit-batch-uploader/issues)

> [!IMPORTANT]
> **Development status — release pause / reliability refactor**
>
> Regular feature releases are temporarily paused while I refactor the codebase and focus on predictable behavior, maintainability, and reliable upload and recovery workflows. The project is not abandoned. There is no committed release date; new releases will follow validation rather than a feature schedule.
>
> **v3.3.0 is the latest published release and the last version documented as compiled and visually checked in Unity.** Changes on development branches or in the Unreleased changelog are not release features and may be incomplete or untested.

## Built for creators who maintain more than one outfit

Instead of duplicating an entire avatar for every outfit or manually repeating SDK operations, maintain a single avatar hierarchy with a dedicated outfit container. The uploader selects the appropriate objects, applies your saved configuration and Blueprint ID, then uses the VRChat SDK to build and upload.

| Capability | What it does |
| --- | --- |
| Batch upload | Organizes selected outfits by target platform to reduce unnecessary platform switches. |
| Blueprint management | Stores the avatar ID associated with each outfit; supports first-time avatar creation with Express or Advanced setup. |
| Outfit configuration | Applies per-outfit blendshapes, accessories and optional FaceEmo assignments. |
| Performance visibility | Displays Contacts, realtime Lights, expression parameter costs and estimated texture VRAM. |
| Texture optimization | Previews compression and resolution changes; optional accessory texture inclusion. |
| Workflow recovery | Preserves the normal batch queue across Unity domain reloads; provides dry-run, retry and diagnostic tools. |
| Project persistence | Stores outfit configuration and version data in project-local JSON files with backup recovery. |

## Technical design

The tool is an Editor-side integration, not an alternative to the VRChat SDK. Each direct child of the configurable `Outfits` parent represents a separate upload configuration. The selected outfit is activated and tagged `Untagged`; other outfits are excluded using `EditorOnly`. The avatar's `PipelineManager` receives the intended Blueprint ID. Selected accessory and FaceEmo objects follow the same inclusion model.

```text
Avatar (VRCAvatarDescriptor + PipelineManager)
├── Body (shared mesh, rig and configuration)
├── Outfits
│   ├── Outfit A
│   ├── Outfit B
│   └── Outfit C
└── Items (optional shared accessories)
```

The upload queue groups targets by platform. Unity's session storage supports resuming normal batches after a domain reload; it is not a guarantee of recovery from crashes or every interruption. Some SDK conveniences rely on internal APIs and operate on a best-effort basis.

## Getting started

1. Back up your avatar project and scene.
2. Install Unity 2022.3.x and the VRChat Avatars SDK through the VRChat Creator Companion. Install the Unity build support modules required for your target platforms.
3. Download the [published Unity package](https://github.com/TheSilentD3ath/VRChat-outfit-batch-uploader/releases/tag/3.3.0) and import it into your avatar project. Alternatively, copy the package folder containing `Editor/` into `Assets/`. Avoid duplicate installations.
4. Open **Tools → Shiro → Outfit Batch Uploader** and log in through the VRChat SDK Control Panel.
5. Assign your avatar root, skin renderer and outfit container. Verify each Blueprint ID, platform and release setting before uploading.
6. Start with a single outfit, then use **Dry Run** and **Upload All** when the configuration is correct.

Optional integrations: VRCFury, FaceEmo and Modular Avatar (needed for the FaceEmo workflow). Thry's Avatar Performance Tools is not required for the built-in texture optimizer.

> [!WARNING]
> This tool modifies scene state, invokes SDK uploads and can change shared texture import settings. A wrong Blueprint ID can update an unintended avatar. Texture import changes are not undoable through Unity's normal Undo mechanism. Use backups, verify upload targets and review the dry run; do not treat automation as a substitute for checking your configuration.

## Documentation

| Area | Guide |
| --- | --- |
| Installation and first upload | [Installation](Wiki/Installation.md) · [Getting started](Wiki/Getting-Started.md) |
| Upload workflow | [Interface](Wiki/User-Interface.md) · [Uploading](Wiki/Uploading.md) · [New outfit setup](Wiki/New-Outfit-Setup.md) |
| Outfit configuration | [Items](Wiki/Items.md) · [Blendshapes](Wiki/Blendshapes.md) · [FaceEmo](Wiki/FaceEmo.md) |
| Optimization and diagnostics | [VRAM](Wiki/VRAM-Optimization.md) · [Budget counters](Wiki/Budget-Counters.md) · [Troubleshooting](Wiki/Troubleshooting.md) |
| German documentation | [Deutsches Handbuch](Wiki/Deutsch.md) |

Settings are stored in `ProjectSettings/ShiroOutfit_data.json` and `ProjectSettings/ShiroOutfit_versions.json`; global defaults remain in EditorPrefs. Both project JSON files use atomic writes and backup recovery. Keep these files private and backed up; do not include personal avatar data in public bug reports.

## Engineering, security and AI transparency

Reliability, user control and security take priority over adding features. I use AI-assisted development tools, including Anthropic's Claude, openly for tasks such as code analysis, finding potential bugs, exploring fixes and refactoring. AI output is not treated as authoritative. Code intended for release is human-reviewed and tested in Unity; work in progress may not yet have completed those checks. AI assistance is not a substitute for review or a guarantee that the software is free of defects.

See [AI usage and contribution policy](CONTRIBUTING.md) and [Security policy](SECURITY.md) for expectations and reporting procedures. Bug reports, reproducible test cases and well-scoped contributions are welcome during the release pause.

## Credits and related projects

A special thank you to my VRChat friends and fellow creators who help stress-test the tool in real avatar projects, actively try to break it, and report the issues they uncover. Your feedback helps shape a more dependable tool.

**[Synthos Batch Uploader](https://github.com/GRIMREAPER35487/VRC-Batch-Uploader)** — independently maintained by Synthos (GRIMREAPER35487), originally based on this project's v1.0 code. Thank you for the thoughtful upstream credit and for taking the concept in a different direction. It is great to see how two projects can evolve from the same starting point. The projects are maintained independently, with distinct features and release cycles; this repository does not certify or support the fork.

The texture optimizer follows recommendations from [Thry's Avatar Performance Tools](https://github.com/Thryrallo/VRC-Avatar-Performance-Tools). Thanks also to the developers of the optional integrations.

## License

[MIT](LICENSE). Free and open source. Independent community project; not affiliated with or endorsed by VRChat or Unity.
