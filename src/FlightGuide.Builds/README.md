# The update app

Builds the three data files that FlightGuide downloads: the map, Wikipedia and the borders. It is for maintainers and is not in
the release zip.

```
dotnet run --project src\FlightGuide.Builds
```

This shows a menu. With a command it does only that, for example `dotnet run --project src\FlightGuide.Builds -- wiki`.

| Data file | Commands | Needs |
|---|---|---|
| Wikipedia, `data\wiki.sqlite` | `wiki` | About 5 GB of downloads |
| Borders, `data\regions.json` | `borders` | A small download |
| Map, `data\map.sqlite` | `planet`, then `map` | About 95 GB for the world map file, and 10 GB for the result |

The three do not depend on each other: build only what you want to renew. `wiki` also does `atlas` and `fame`, which renew only that
part of an existing `wiki.sqlite`.

After a build it shows how much there is of everything, and how much there was. When more than 10% of one kind is missing, it stops and
the old file stays.

## Put new data on GitHub

`publish` uses GitHub's own program. Once: `winget install GitHub.cli`, open a new PowerShell window, and `gh auth login`.

1. Start FlightGuide with the new files and look at the Data page and the map.
2. Close FlightGuide and run `publish`. It packs the files into `data\github`, shows what will change, and asks before anything goes online.

It uploads to the release with the tag `data`, and `data.json` last. FlightGuide reads that file to see what there is, so until then users
keep what was online. When it stops halfway, run it again: it goes on where it was.

`undo` goes back to the version before. Users who have the newest version already keep it, until you publish a better one.

New data does not need a new version of FlightGuide.

## Sign a release

FlightGuide only installs an update that is signed with the release key. This also needs `gh`, see above.

Once: `key` makes the key and asks for a password. It makes two files:

- `flightguide-release-key.pem` in your user folder is the private key. Keep a copy of it and the password in a safe place outside GitHub.
  If you lose it, people have to download the next version by hand. Never put it in Git.
- `src\FlightGuide\Updates\release-key.pem` is the public key. Commit it: it is built into FlightGuide.

For every release: `sign v1.2.0` takes the zip from the draft on GitHub, signs it and adds the signature to the draft. Publish it after that.
