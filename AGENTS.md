# Agent notes

- Language for code, comments, UI texts, commits and docs: American English. Every UI text also gets a translation in each of the 54 other `Resources.<culture>.resx` files next to `Resources.resx` in `LibreHardwareMonitor.Avalonia/LibreHardwareMonitor.Avalonia.Localization/Resources`, with the placeholders of the English text. German is written by hand, the others are machine translated. A new language also goes into `AppCulture`.
- This is an independent fork of LibreHardwareMonitor. Its app is shown to users as Hardware Buddy. Open no issues, discussions or pull requests upstream unless the owner asks.
- The repository holds the Avalonia app and the library. Upstream's Windows Forms app is removed; changes to it are not adopted.
- Never rename the program file `LibreHardwareMonitor.Avalonia.exe`, the settings, log and data folders named `LibreHardwareMonitor`, the autostart task, the CSV file prefix, namespaces or settings keys. Installed copies depend on them.
- Every user-visible change gets an entry under Unreleased in `CHANGELOG.md`. The README section 🔀 Differences from upstream stays a complete list of what differs from upstream commit 9e2d677.

## README style

- Centered icon on top, title, bold tagline, one badge row (at most six).
- Every `##` heading starts with an emoji. Fixed ones: ✨ Features,
  📦 Installation, 🚀 Usage, ⚙️ Configuration, 🖼️ Screenshots,
  🩺 Troubleshooting, 💬 Support, 🙏 Credits, 📄 License. Other sections get
  a fitting emoji of their own, never one twice per file.
- Install path first, features as bullets, configuration as a table, one
  screenshot when there is a UI, GitHub alerts for warnings.

## Verified for real

A change counts as checked only when:

1. The library and the app build: `dotnet build LibreHardwareMonitor.Avalonia\LibreHardwareMonitor.Avalonia\LibreHardwareMonitor.Avalonia.csproj -c Release -p:Platform=x64`, with `-p:TargetFrameworks=net10.0` when only the .NET 10 SDK is installed. A change to the Super I/O board code or its data file also passes `dotnet run --project tools\SuperIOBoardData\SuperIOBoardData.csproj -c Release -p:Platform=x64 -- verify LibreHardwareMonitorLib\Resources\SuperIOBoards.txt`. The repository has no unit test project.
2. Hardware Buddy was started with administrator rights on real hardware and the changed view, window or sensor was looked at. Window state, tray restore and column drags were checked in the real Windows window with real mouse input, since a headless render misses them.

## Branches and releases

- Default branch: `master`. Pull requests are squash merged and need the check `build`.
- A change to the README alone is pushed straight to `master`, without a pull request.
- After a stable release, update the version, date, download link, size in KB and SHA-256 of the win-x64 zip in `packaging/symenu/Hardware_Buddy.sps`. The owner publishes the file for SyMenu with SPS Builder.
- A pre-release needs approval first, except the one the board run below publishes. It is made by hand from a green `master` run: the tag is `v` plus the version the workflow stamps from `Directory.Build.props` (`0.9.6` becomes `0.9.7-pre<run number>`), the assets are the files of that run's artifact `Hardware Buddy release`: the three zips `LibreHardwareMonitor-<version>-win-<arch>.zip` and their `.sig` files, made and signed by the `sign` job (installed copies refuse a zip without a valid signature, so never zip by hand), and the notes list the pull requests since the previous pre-release.
- A release needs approval first. A pull request sets the new version in `Directory.Build.props`, which the workflow then keeps as it is, and moves the entries under Unreleased in `CHANGELOG.md` to a section of that version. The release is made like a pre-release from the `master` run of that merge, with the tag `v<version>`, not marked as a pre-release, and the notes summarize the changelog section.

## Upstream automation

| Upstream | Kind | Intake | Release |
|---|---|---|---|
| LibreHardwareMonitor/LibreHardwareMonitor | Fork source | `.github/workflows/upstream.yml`, Mondays and on demand: lists upstream `master` commits after the one in `.github/upstream-reviewed` in the run summary, grouped by area, and opens no issue. Commits are reviewed internally and adopted one at a time through pull requests, never merged wholesale; adopted changes go into the README differences list. After a review, the marker file moves to the newest reviewed commit | Manual, except a pre-release for new boards |

- Agent run: the `agent` job of `upstream.yml`, when upstream touched motherboards after `.github/upstream-boards-checked`. The agent has read access only and no shell; it adds boards that are new to `SuperIOBoards.txt`, by SMBIOS product name only. The `propose` job checks that every name came from upstream, looks up the upstream pull request and its author on GitHub, writes the `CHANGELOG.md` and `README.md` lines itself and opens one pull request on an `automation/boards-` branch. The `merge` job merges it only when `.github/scripts/board_only.py` finds nothing but new boards, the marker moves forward on upstream and the build passes on the branch. A pre-release of a fresh `master` build follows when everything since the last release passes the same check. Anything else waits for the owner and the run ends red with "Needs the owner.". Close a board pull request to reject it, then move the marker by hand. Needs the secret `CLAUDE_CODE_OAUTH_TOKEN` and the setting that lets GitHub Actions create pull requests; pause it with the variable `BOARD_AGENT=false`.
