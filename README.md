# Mix Calculator for Schedule I

A phone app for [Schedule I](https://store.steampowered.com/app/3164500/Schedule_I/) that shows what a mix will do and earn before you make it. It can also find the most profitable mix for you.

This is an unofficial fan-made mod. It isn't made or supported by the game's developer.

## What it does

- **Try a mix:** pick a product, tap ingredients, and see the effects, sell price and ingredient cost right away.
- **Find best mix:** searches for the mix with the biggest gap between sell price and ingredient cost, using up to 4 ingredients, or up to 8 if you raise the limit with the **+** button. If a mix you made yourself is better, it keeps yours.
- **Mix for a VIP order:** with [VIP Orders](https://github.com/vitiuaprevot/Schedule1-VIPOrdersMod) 0.13.0 or later installed too, a green button shows up next to **Find best mix** when a client wants something. Tap it, and the app looks for the recipe with the fewest ingredients they'll take. With several clients, tap again for the next one.
- **Only what you've unlocked:** shows the products and ingredients you have unlocked. You can turn this off.
- **Real numbers:** effects and prices come from the game's own mixing and pricing functions.
- **Doesn't touch your save:** it only reads information from the game.

## Install

You need the normal Steam version of the game (not the `alternate` beta branch).

1. Install [MelonLoader](https://github.com/LavaGang/MelonLoader/releases). Version 0.7.3 is the one this was tested with.
2. Install [S1API (Forked)](https://github.com/ifBars/S1API/releases) **3.3.0-beta.3** (it's marked as a pre-release) by copying its `Mods`, `Plugins` and `UserLibs` folders into your Schedule I folder. Game version 0.4.8 needs this one: with older versions the game closes while it starts.
3. Download [`MixCalculator.dll`](download/MixCalculator.dll) and put it in the `Mods` folder inside your Schedule I folder.
4. Start the game, load a save, and open **Mix Calc** on your phone.

Back up your saves before you start using mods. They are in `%USERPROFILE%\AppData\LocalLow\TVGS\Schedule I\Saves`.

To uninstall, close the game and delete `MixCalculator.dll` from `Mods`.

## Good to know

- Money is per unit, and doesn't include what the base product cost you.
- Searches with more than 4 ingredients skip weaker mixes to save time. The app then says that not every mix was checked.
- Tested with game version 0.4.8f10. A game update can break it.
- Co-op hasn't been tested with two real players.

## What changed

- **1.2.1:** the bold text uses the game's own font again.

## Build it yourself

You need a recent .NET SDK, the .NET 6 runtime, and the game with MelonLoader and S1API installed. Start the game once first, so MelonLoader can create the files the build needs.

```
dotnet build src/MixCalculator.csproj -c Release
```

If your game or .NET 6 runtime is somewhere else, add `-p:Game="D:\Path\To\Schedule I"` or `-p:Net6="C:\Path\To\Microsoft.NETCore.App\6.0.x"`.

Run the search tests (they don't need the game, but they do need .NET 10):

```
dotnet run --project tests
```
