# The toolbar addons

Two windows in the sim, each with its own button in the toolbar. You can install one without the other, on the Settings page.

- **FG Map**: the map, the guide book, the guide's microphone, and buttons that put a place in the GPS's flight plan. The rest of this file is about it.
- **FG Subs**: only the sentence the guide's voice is saying now. Its page is `Web\subtitles`, which asks `/api/subtitle` four times a second
  (`Subtitles.cs` decides what and how long). Its add-on is `ToolbarPanel\SubtitlesSources`.

## Two halves

| | The page (this folder) | The add-on (`ToolbarPanel\PackageSources`) |
|---|---|---|
| What | Everything you see | A window with a frame around the page, and the page's way to the sim |
| Served by | FlightGuide, `http://127.0.0.1:47801/panel/index.html` | The sim, from its Community folder |
| After a change | Install FlightGuide, open the panel again | Close the sim, `tools\install-panel.ps1`, commit `ToolbarPanel\Built`, start the sim |

`ToolbarPanel\Built` has both add-ons ready-built. FlightGuide ships them and the Settings page installs them, so a user needs no SDK.
A test fails when they are older than their sources.

So put everything you can in the page. The page cannot reach the sim itself. It asks the add-on with a message:
`{id, question: 'route' | 'next' | 'spot' | 'send', details}`, and gets `{id, answer}` or `{id, problem}` back.

## The scripts of the page

Plain scripts without a build step, loaded in this order by `index.html`. Each part is one object.

| File | What |
|---|---|
| `elements.js` | Making elements; the icons |
| `server.js` | Questions to FlightGuide (`PageServer.cs`), and reporting problems to its log |
| `places.js` | Distances and directions; the places from `/api/status` |
| `gps.js` | `Gps`: reads and changes the flight plan. Draws nothing |
| `map.js` | `PlacesMap`: the plane, the ranges, the line of the flight plan, the markers |
| `list.js` | `PlaceList`: the guide book and the open place. `OverList`: a page over the list |
| `plan.js` | `FlightPlan`: the line, the numbers, "In route", and Add, Go now and Undo. It also sends the line to FlightGuide, for the desktop's map |
| `article.js` | `Article`: the Wikipedia article with its picture, and reading it aloud |
| `tours.js`, `talk.js` | `Tours`: choosing a tour and the fame. `Talk`: the microphone, hidden without generative AI |
| `telling.js` | `Telling`: the card of what the guide is telling about by itself |
| `panel.js` | `Panel`: what the parts share, and asking `/api/status` once a second and drawing the answer |

The list's groups and texts come from C#, the same code as the Flight page: `Web\Pages\PlaceGroups.cs`, with the panel's own words in
`ListWording.cs`.

## The sim's browser is Chrome 49, from 2016

- No `async`, `?.`, `??`, `**` or `{...object}`. One such sign and the whole script does not run. `PanelSyntaxTests` checks it.
- No CSS grid, `gap` or variables, and no `NodeList.forEach` (use `Array.from`). No test sees these.
- Its font misses many letters and signs: use SVG for icons. FlightGuide serves Windows' own font for the text.
- A press can take longer than a second. So nothing is drawn while the button is down, or it would be a new button when you let go.

## Testing

`dotnet test` runs the scripts with an imitation of the sim (`FlightGuide.Tests\Panel`). Drawing is not tested: open the address above in
a browser to look at it. There the buttons for the GPS are missing, because there is no sim around it.

## Keep these checks: they prevent a wrong route

- **Read the plan again right before changing it.** You can have changed it in the GPS yourself.
- **Change nothing when the plan or the destination is suddenly gone.** A GPS with a problem answers with an empty plan. You can go on after
  opening the place again.
- **Read it again after sending**, until the GPS shows the change and all your stops from the next one on. A GPS can ignore a plan, or lose a
  point of it, without saying so.
- **Find the next stop from the GPS's distance and bearing** (`stopsAtNext`). The position it gives can be an old one.
- **Ask for the next stop last**, after the plan and its points. You can pass a waypoint while the plan is on its way.
- **Change nothing when the next stop is unclear.** The place could end up behind you, and the plane would turn back.
- **Send a "present position" point first when it must fly straight to the next stop.** Otherwise the GPS chooses a leg by itself.
- **Never fly straight to a stop on the ground when the plan has a departure procedure**: that skips the procedure.
- **Never go past the airport at the end**, also when the GPS has it as an ordinary waypoint, and never halfway an airway.
- **A stop with a name is the pilot's own**, never a place of FlightGuide, also when it is on the same spot. Undo must not take it out.
- **Ignore a reading that began before you pressed a button.** It would bring the old plan back.
