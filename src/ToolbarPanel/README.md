# The toolbar addons for the sim

The source of FG Map and FG Subs, the two windows in the toolbar of Microsoft Flight Simulator 2024. This is not a .NET project: the
SDK of the sim builds it.

| Folder | What |
|---|---|
| `PackageSources\` | FG Map |
| `SubtitlesSources\` | FG Subs |
| `PackageDefinitions\`, `flightguide-toolbar-panel.xml` | What the SDK builds |
| `Built\` | Both addons, ready-built. FlightGuide has these inside and installs them from its Settings page |

After a change here:

1. Install the MSFS 2024 SDK, if you do not have it, and close the sim.
2. Run `powershell -ExecutionPolicy Bypass -File tools\install-panel.ps1` in the root of the repository. It builds both addons into
   `Built\` and puts them in the sim.
3. Commit `Built\` too. A test fails when it is older than its sources.

Most of what you see in the windows is not here but in the pages that FlightGuide serves. Changing those needs no SDK: see
[the panel's README](../FlightGuide/Web/panel/README.md).
