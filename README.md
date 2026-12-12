# Fanfare

Floating milestone announcements and rolling cat rewards for Kenshi on Meitou.

![Quest completion and payout](docs/media/quest-complete.gif)

[Browse all eleven animated examples](docs/media/) · [Installation and event rules](README.txt)

## Build

Use the .NET 11 SDK on Windows with the newest Meitou installed. This build targets
0.27.1-nightly.20261211.2. Run `dotnet build -c Release` to create
`dist/Fanfare`. Set the MSBuild property `Game` to override the client folder.
Only the four files in that distribution folder belong in the mod package.

## Checks

Set `KENSHI_PATH` to the Kenshi folder containing the optional QuestLog,
GuildQuests and ProvingGroundsMeitou mods. Run
`dotnet run -c Release --project Check` to bind the game hooks and exercise
milestone filters, saved firsts, queue timing and simulated HUD frames.
The examples use staged events rendered in the game. The release has no demo loop.
