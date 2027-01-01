# FlightGuide

A voice tour guide for Microsoft Flight Simulator 2024. While you fly, it tells you about the castles, mountains, cities and
history you pass, and you can ask it questions with a push-to-talk key.

- It knows where you are, from OpenStreetMap, Wikipedia and Natural Earth.
- It speaks English with its own voice, and says local names the way the locals do.
- It works without AI: then it reads Wikipedia aloud. For conversations it uses Claude Desktop, or your own API key for Claude,
  OpenAI or Gemini.
- Its map and subtitles are also windows in the sim's toolbar.
- You choose the tour: a preset, or one you make yourself.

## What you need

- Windows 11 and Microsoft Flight Simulator 2024
- 14 GB of free disk space for the downloads. The data takes 10 GB of that in the end
- Internet
- To ask questions: a microphone, and Claude Desktop or an API key

## Install

1. Download the zip from [Releases](https://github.com/sdenboer/FlightGuide/releases) and unzip it, for example to `C:\Games`. Not to
   Program Files, and not to a folder that OneDrive keeps online.
2. Start `FlightGuide.exe`. Windows may say it does not know this program: choose More info, Run anyway.
3. On the Data page, download Map, Wikipedia and Borders (3.5 GB). You can stop and go on later.
4. In Settings, under Toolbar addons, install FG Map and FG Subs if you want FlightGuide inside the sim. Restart the sim if it is running.

## Fly

1. Start FlightGuide and the sim, and load a flight.
2. Look at the bottom of FlightGuide's menu. If it says Not ready, click it to see what to fix.
3. Pick a tour on the Flight page.
4. Take off. The guide stays quiet on the ground and starts when you pass something. The first time, it downloads its voice.

Minimise FlightGuide while you fly. Closing the window stops it.

## Choose what you hear about

You do this at the top of the Flight page.

**Tour** is the theme: Sightseeing, History, Military, Nature, Engineering, Culture or Curiosities. Press + to make your own: give it a
name and tick what you want, such as castles, lighthouses, glaciers, shipwrecks or bridges. The pencil changes or deletes it.

**Fame** is how well known a place must be: Famous, National, Local or Everything. Choose a lower one if you hear too little.

**Focus** is for your own words, such as "castles" or "WW2". Only with AI.

In Settings, under Commentary, you choose when the guide talks by itself:

- **Sights:** it points out places you pass. Choose how often, from every 45 seconds to every 10 minutes, and how far away they can be.
- **Stories:** when there is nothing to point out, it tells what once happened around here, or about the region. It remembers what you
  heard on earlier flights and tells new ones first. This is off until you turn it on.

## The map and the list

The Flight page shows your plane, the places around you, and what the guide said. The list groups them:

| Group | Places |
|---|---|
| Your picks | You gave a star |
| Ahead | Just in front of you |
| On your course | Further along your way |
| Around you | Close by, on any side |
| Passed | From the last 10 minutes |
| Recommendations | Well known, but further away |
| Along GPS route | The best places near the route in your GPS that are still ahead. Keep FG Map open in the sim |

A yellow ring means the place fits your tour.

Click a place to open it. You can have the guide tell about it, read its Wikipedia or Atlas Obscura page, add it to your picks, or hide it.
Hidden places come back in Settings.

Drag the map to look around somewhere else. When you zoom in, it also shows places for your tour that are not in the list. Center goes
back to your plane, and Ranges shows how far FlightGuide looks. With FG Map open in the sim, you also see your flight plan as a purple line.

## Talk to the guide

AI is off at first. Turn it on in Settings, under Guide, and choose a provider. Then choose a talk key under Voice and
microphone: press the button next to Push to Talk, and then the key or combination you want.

You can ask things like:

- "What's that village at my two o'clock?"
- "What road is this?"
- "How long to Utrecht?"
- "What did we just pass?"
- "Tell me more"

### With an API key

Paste your key and pick a model. Hold the talk key, ask, and let go. You can also interrupt the guide that way. The first time, it
downloads a speech model.

This way the guide can also:

- **Plan a tour:** ask "plan a tour". It suggests up to five stops, and if you say yes, they become your picks on the map.
- **Look back:** ask "what did we see?" for the places it told you about on this flight.
- **Search the web** for facts, news or opening hours, if you fill in a key from Serper.

The provider may charge you. Models are marked from $ to $$$$, and Max price hides the expensive ones. Your voice is turned into text on
your own PC. The provider gets that text, and where you are.

### With Claude Desktop

Follow the three steps on the Settings page, then hold the talk key while you talk. Claude does the talking, so FlightGuide does not speak
up by itself and FG Subs stays empty. With a talk key set, your microphone is muted until you hold it, also in other programs.

## The toolbar windows

Install them in Settings, under Toolbar addons. Each has its own button in the sim's toolbar, and you can use one without the other.
FlightGuide must be running.

### FG Map

The map and the list inside the sim. Here you can also read articles and add places to your GPS.

| Button | What it does |
|---|---|
| Target | Keeps the plane in the middle. Dragging the map turns it off |
| Dashed circle | Shows how far FlightGuide looks: around you, ahead, and along your course |
| Lines | Shows or hides the list |
| + and − | Zoom |
| Microphone | Click to talk, click again when you're done. Not there when AI is off |

The microphone is green when you can talk, red while it listens, blue while the guide talks, and faded when you have no talk key.
Next to it you see what the guide is doing: Listening, Thinking, Talking or Paused. If something is wrong, it says what.

When the guide talks by itself, a card shows the place and where to look, such as "Ahead on the left". With Story, it is about something
that happened nearby. With About this area, it is about the region. Click the card for the article. The place gets a blue ring
on the map, or an arrow at the edge when it is off the map.

Places are icons, or dots when they have no article or you zoom out. Recommendations are faded, your picks glow yellow, and the purple line
is your flight plan. The numbers are the order of the places in it.

The button above the list changes your tour and fame. The list has the same groups as in the app, with one more at the top: In route, for
the places in your flight plan. Click a place to open it:

| Button | What it does |
|---|---|
| Speech bubble | The guide tells about it. Not with Claude Desktop |
| W | Opens the Wikipedia article. The speaker behind a title reads that part aloud |
| Star | Adds it to your picks, or takes it off |
| Add | Puts it in your GPS's flight plan, where it is the smallest detour |
| Go now | Makes it your next stop. Without a flight plan, it starts one |
| Curved arrow | Takes it out of your flight plan |

The minutes on Add and Go now are how much longer your flight gets. Without a flight plan, they are how long it takes to get there. Check
your GPS after you change the plan.

### FG Subs

Subtitles: the sentence the guide is saying now. A bigger window gives bigger text.

## More settings

**Voice and microphone**

- **Voice** and **Speed:** ten voices, American and British. Test voice lets you hear one.
- **Headset sound:** makes the voice sound as if it comes through the Intercom, the Radio or a Handheld radio. Off at first.
- **Microphone:** which microphone to use.
- **Speech model:** try a larger one if it often mishears you. It can run on your graphics card instead of the processor.
- **More phrases:** what you say to hear more about the same thing, such as "tell me more".
- **Push to Talk:** the key you hold to talk.
- **Pause Commentary:** a key that stops the guide. Press it again and it talks by itself again. It still answers your questions.
- **On-Demand Commentary:** keys that have the guide tell something now, also while it is paused. Point Out a Sight is about a place you can
  see, Tell a Story is about the area, and Surprise Me is a sight, or a story when there is none. Not with Claude Desktop.

**Places**

- **Range:** Auto follows your speed and height. Custom uses your own distances.
- **Towns within:** how far around you the guide knows the towns.
- **Recommendations:** how far away they can be, and how many you see.
- **Along GPS route:** the corridor is how far to each side of the route it looks. The route is cut into sections, and each one shows its
  best places.

**App**

- **Theme:** light, dark, or the same as Windows.
- **Map server:** for another map than OpenStreetMap.
- **Debug mode:** saves the whole log in `flightguide.log`, with your settings. Without it, only errors are saved there.

## Problems

Most messages say what to do. For these you may need more:

| Problem | Try this |
|---|---|
| "Waiting for sim" | Load a flight |
| No button in the sim's toolbar | Install the window in Settings and restart the sim |
| "FlightGuide is off" in the sim | Start FlightGuide on the same PC |
| The guide says nothing | It is quiet on the ground. In the air, press Test voice in Settings. If you hear that, check Sights, your Pause Commentary key and Fame |
| "No talk key" | Choose one in Settings, under Voice and microphone |
| It doesn't hear you | Check the microphone in Settings, and whether Windows lets apps use it |
| "AI limit reached" | Check your account at the provider, or wait |
| "Claude Desktop has never started them" | Do step 2 in Settings again, and quit Claude Desktop completely before you restart it |
| "Your GPS didn't take it" | Look at the plan in your GPS, then try again |
| "Next waypoint is in your plan twice" | Activate the right leg in your GPS, then try again |
| A download stopped | Press Download again. It goes on where it was |
| "Sim not found" in Settings | FlightGuide can't find the sim's Community folder on this PC |

Still stuck? The Log page says more. **Create report** there makes a zip in `data\reports` that you can send along. It has the errors and
your settings, but not your name, keys, position or conversations.

## Update and remove

FlightGuide shows Update in its menu when there is a new version. Press it, and FlightGuide downloads the new version, closes and starts
again. Your settings and data stay. Restart Claude Desktop afterwards, if you use it.

After an update, look at Toolbar addons in Settings: if there is a newer FG Map or FG Subs, it says Update there. The Data page has an
Update button when there is new map, Wikipedia or border data.

Your settings, tours and data are in the `data` folder, beside `FlightGuide.exe`. API keys are in Windows Credential Manager.

To remove it, first remove the toolbar windows in Settings, then delete the folder. API keys stay in Windows Credential Manager until you
delete them there.

## Build it

You need Windows, the [.NET SDK](https://dotnet.microsoft.com/download) of the version in [global.json](global.json), and nothing else.

```
dotnet build
dotnet test
powershell -ExecutionPolicy Bypass -File tools\publish.ps1
```

The last one puts the app in `artifacts\publish`. It keeps its data and settings in `data`, in the root of the repository.

[CLAUDE.md](CLAUDE.md) has the layout of the repository, the architecture and the coding guidelines. They are for people and for AI
assistants.

## Release it

1. Push `master`: `git push origin master`. Wait until the Test run under [Actions](https://github.com/sdenboer/FlightGuide/actions) is green.
2. Make a tag with the new version: `git tag vMAJOR.MINOR.PATCH`.
3. Push the tag: `git push origin vMAJOR.MINOR.PATCH`.
4. GitHub runs the tests, makes the zip and puts it on a draft release. If something fails, there is no draft and nothing is published.
5. Sign the draft: `dotnet run --project src\FlightGuide.Builds -- sign vMAJOR.MINOR.PATCH`. It asks for the password of the release key.
   FlightGuide does not offer or install an update without this signature.
6. Open the draft under [Releases](https://github.com/sdenboer/FlightGuide/releases), read it and press Publish release.

[The update app](src/FlightGuide.Builds/README.md) has more about the key.

The data files are not part of this.

## Licence

Copyright (C) 2026 Sven den Boer. [GNU General Public License, version 3](LICENSE).

[packaging/licenses/README.txt](packaging/licenses/README.txt) lists what others made, and
[packaging/data-licences.txt](packaging/data-licences.txt) the licences of the data files. The map data is
© OpenStreetMap contributors.

FlightGuide is not made or endorsed by Microsoft.
