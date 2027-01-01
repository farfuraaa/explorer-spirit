# Explorer Spirit

A mod for Rain World.

Explorer Spirit gives you another reason to explore every region to the fullest. Ever left a region feeling that you missed something? Now you can see if you've been to all the rooms, and what percentage you've visited.

Additionally, delicious goldnuts are hidden in the most remote places of each region, so you can feel sure that you really reached its edges.

![The map with the room and goldnut counters](images/map-and-counters.jpg)

## What it does

- Opening the map shows how many rooms of the region you have visited, and the percentage.
- Each region hides up to 12 glowing goldnuts, usually at least 8. Dead ends come first, then the rooms farthest from the region's gates. Shelters are never used.
- When you finish a goldnut, the bar at the bottom of the screen shows your count going up by one.
- A goldnut counts only when you have eaten all of it. Until then, it goes back to its own room when you sleep.
- A goldnut is a little bigger than a rock and behaves like one: you can throw it, it bounces and rolls, and it stuns what it hits.
- Every region is set up by itself the first time you enter it, and your progress is kept in your normal save.

![A goldnut lying on the ground next to the slugcat](images/goldnut.jpg)

![The count going up after eating a goldnut](images/eating-message.jpg)

## Install

1. Download this repository (**Code**, then **Download ZIP**).
2. Copy the folder `mod/roomcounter` into `Rain World/RainWorld_Data/StreamingAssets/mods`.
3. Start the game, open **Remix**, tick **Explorer Spirit** and apply.

Made for Rain World 1.11.8.

## Settings

In Remix you can switch these on or off. All of them are on by default:

- show the rooms on the map
- show the percentage on the map
- show the goldnuts on the map
- put goldnuts in the world (the ones you already ate stay counted)
- count rooms you visited before installing the mod

Two more are off by default: show how many rooms are left instead of how many you visited, and always show the counters instead of only on the map.

![The options in Remix](images/remix-options.jpg)

## Building

You need the .NET SDK and the game installed.

```
cd source
dotnet build -c Release -p:GameDir="C:\Program Files (x86)\Steam\steamapps\common\Rain World"
```

Copy `bin/Release/net48/RoomCounter.dll` to `mod/roomcounter/plugins`.

Adding `-p:Dev=1` makes a test build for BepInEx ScriptEngine, with extra keys: F7 jumps to the next goldnut room, F8 tours every region and logs where the goldnuts are, F9 goes to a shelter with a goldnut, F10 leaves the room through a pipe, and F11 closes the shelter.
