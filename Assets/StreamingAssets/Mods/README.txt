Mods go here: one folder per mod. Mod folders load in name order after the base game's files, and a file whose id matches
an earlier one replaces it. Nothing is ever dropped: a missing or bad value is reported in the Unity console and filled with
a fitting value, so a mistake in a file never removes it from the game.

A mod folder can hold any of these folders, each of .txt files in the same format as the base game's:

  Goods/         kinds of cargo
  Economies/     what a kind of station is for
  Factions/      default.txt: what a faction's people call the player at each standing
  Hails/         messages stations send the player unasked: warnings, traffic control, adverts, beacons
  News/          news items, each sent by a broadcaster
  Broadcasters/  the news networks the player subscribes to
  Missions/      mission types: an offer, what to do, the reward
  Comms/         the lines of the comms menu

The base game's own files are the examples to copy. Docs/ContactFiles.md in the project has the full standard.

Not every folder is read by the game yet. Goods, Economies, Hails, News, Broadcasters and Factions/default.txt are.
Missions and Comms are being built, and their files are read once their loaders are in.
