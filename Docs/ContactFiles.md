# Contact files: news, missions, comms and hails

**Status: draft.** Nothing in the game reads these files yet. Everything that can be data is a file: the vanilla files are both the game's content and the examples modders work from. Fields marked **(proposal)** touch open design and need a decision before code reads them.

## Folders

```
Assets/StreamingAssets/
  Broadcasters/  the news networks the player subscribes to
  News/       news pings: anything that happened out there (price shocks, border changes, later supernovae)
  Missions/   mission types: an offer, what to do, the reward
  Comms/      options the player can ask the targeted station for over comms
  Hails/      messages sent to the player unasked, by a station or a ship
  Factions/   the default faction, which for now holds what a faction's people call the player at each standing
  Goods/, Economies/   (existing)
  Mods/<mod>/ any of the above
```

There are two kinds of ping. Price pings carry prices and have no files here. News pings carry news, and each file in News is one item a news ping can carry.

Full worked example: `News/sol-helios-lattice.txt`, which uses every optional field.

## Shared rules (same as Goods and Economies)

- One definition per file, `key: value` lines, `#` for comments. File name = id + `.txt`, lower case, words joined by `-`.
- Keys marked "repeat" can appear on several lines. Text lines are joined as paragraphs.
- `parent: id` copies another definition of the same kind and changes only what the file states. A repeated key set in the child replaces the parent's whole list.
- Mods load in name order after the base files. Same id replaces the earlier one.
- **Important: nothing is ever dropped.** The game has a fallback generator for every key. A missing or bad value (a typo, a bad number, an unknown id) is reported for the modder, and the game fills it with an appropriate random value from the seed. A faction, news item, mission or any other definition always stays in the game.
- No `README.txt` in data folders, since the loader would read it as a definition. Explanations go in file comments or here.

## Fixed by the design (no file can change these)

- Everything travels at light speed from where the sender is when it sends.
- All news comes from a broadcaster. Each broadcaster has an AI in every station, which collects the news where it happens and sends it out as a news ping.
- A news ping goes out a random time after the event (the AI packaging it), picked from the seed so it is the same every game.
- Everything is dated on the sender's clock. News also carries when the event happened (issue #15: sort by arrival or by event).
- Any reply from the player is a request with the light lag both ways.
- Nothing pauses the game.

## Standing

Standing with a faction is a percentage from 0% to 150%. Files write it with a `%`: `needs-standing: 25%`, `reward: standing 3%`.

| Standing | Meaning |
|---|---|
| 0% to 10% | Attack on sight. |
| 50% | Neutral. Every faction starts here. |
| 150% | The top: kept for those the alliance would (symbolically) die for. |

The bands have names, but they are semi-hidden: never shown as a rank, only as the way a faction's people refer to the player. `Factions/default.txt`, the default every faction starts from, lists them as `band: <standing>% <term>` lines, used from that standing up to the next band, with one term picked from the seed when a band has several. Once factions have files of their own, a faction's file can give its own `band:` lines, which replace the default's. Any text can use them through `{you}`.

## Common fields

| Key | Repeat | Meaning |
|---|---|---|
| `id`, `name` | no | Required. |
| `parent` | no | Optional. Missions, comms and hails only: news files do not use it. A file with no trigger, such as `Hails/traffic-base.txt`, is only a base and is never sent. |
| `from` | yes | `station`, `ship` or `any`, then optional filters: `star <name>`, `economy <id>`, `faction <id>`, `ship-kind <word>`. |

Placeholders in text: `{you}` (what the sender's faction calls the player at the player's standing), `{network}` (the broadcaster's name), `{from}`, `{star}`, `{faction}`, `{target}`, `{good}`, `{qty}`, `{credits}`, `{deadline}`, `{event-date}`.

## Broadcasters

Broadcasters are the source of all news, and news is always true. Full worked example: `Broadcasters/solar-herald.txt`.

| Key | Repeat | Meaning |
|---|---|---|
| `id`, `name` | no | Required. |
| `domain` | yes | The news it covers: one news trigger per line, or `all`. A news file names a broadcaster in `network`, and that broadcaster's domain must cover the news file's trigger. If it does not, the problem is reported and the item is kept. |
| `home` | no | Its home star. Its subscriptions run on this star's clock, and its coverage is strongest here. It never makes the news biased. |
| `founded` | no | The year it starts broadcasting, on its home star's clock. Default 0, the start of the game. |
| `price` | no | Credits for one subscription. |
| `term-decades` | no | How long one subscription lasts, in decades of the broadcaster's clock. |
| `promo` | yes | A call to action shown under big news for a player who is not subscribed, such as `This news brought to you by {network}. Subscribe for more.` One line is picked from the seed for each item. |

## News

`from` is the station where the event happens. The broadcaster's AI there sends the ping.


| Key | Repeat | Meaning |
|---|---|---|
| `trigger` | no | Required. What makes the news happen. See the trigger list below. |
| `at` | no | For `scheduled`: the date on the sender's clock, as `year:month:day`. |
| `after` | no | For `after`: the id of another news item, then an optional wait, such as `after: sol-helios-lattice 100 years`. |
| `match` | yes | Narrows the trigger: `good <id>`, `direction up/down`, `economy <id>`, `faction <id>`, `faction founding` (the station's owner is still its founder). |
| `delay-days` | no | The range for the random wait between the event and the news ping, on the sender's clock: `delay-days 1-30`. Each news file sets its own. |
| `network` | no | Required. The id of the broadcaster that sends it. Only its subscribers hear it, unless it is big news. |
| `reach` | no | `system` or `galaxy`. Default `galaxy`. |
| `importance` | no | `big` or `normal`. Big news lands in every player's news box, subscribed or not, with one of the broadcaster's `promo` lines under it. Normal news reaches subscribers only. What counts as big is open. Default `normal`. |
| `headline` | no | Required. |
| `body` | yes | Paragraphs. |
| `effect` | yes | **(proposal)** A shock this news causes: `price <good> x<factor> fade-years <n>`. |

### How news is read and sent

- `BroadcasterCatalog` and `NewsCatalog` (Core) read the files. A news item that cannot be placed (no trigger, a bad date, an `after` that points at nothing or goes round in a circle) becomes a dated story at a seeded year, so it is never dropped.
- `NewsWatcher` (Core) works out each item's event from the seed and the date: a `scheduled` item on its date on the sender's clock, an `after` item the set time after the item it follows, and never if that one never happens. The sending station is one that the `from` lines allow, picked from the item's id. The news ping leaves after the seeded `delay-days` wait and is heard when its light reaches the ship.
- Normal news reaches subscribers only. Big news reaches everyone, with a promo line for a player who is not subscribed. `reach: system` news reaches a ship within 0.1 ly of the sender (a placeholder to tune).
- A news file with no `delay-days` waits 1 to 30 days (a placeholder until the design settles it).
- Only `scheduled` and `after` are built. The other triggers wait for the game to report the events they follow.
- The News page of the ship readout (Tab) lists every item that has reached the ship, by arrival or by event date (click ORDER to switch). The sender's name targets the station. The News tab shows how many are unread.
- Subscriptions cannot be bought yet. The inspector's Test Subscribe All stands in until they can.

### News triggers

| Trigger | Fires when | Status |
|---|---|---|
| `scheduled` | A fixed date on the sender's clock, set with `at`. | Ready to build |
| `after` | Another news item's event has happened, plus an optional wait, set with `after`. The wait counts from the moment the first event happened, not from when news of it arrived, so anyone can react to anything, centenaries included. If the first event never happens, this never happens. | Ready to build |
| `station-founded` | The settlement wave founds a station. | Founding dates exist in code |
| `station-lost` | A station dies out or is destroyed. | Future (supernovae, missions) |
| `border-change` | A station changes owner. | Ownership changes exist in code |
| `war-zone` | A station becomes contested. | The contested label exists in code |
| `war-zone-ended` | A station stops being contested. | The contested label exists in code |
| `faction-born` | A faction splits off a new one. | Splits exist in code |
| `faction-died` | A faction dies out. | Exists in code |
| `price-shock` | A station's price for a good jumps past a threshold. | Planned. Shocks do not exist yet |
| `colony-ship-departed` | A colony ship leaves for a new system. | Designed, not built |
| `colony-ship-arrived` | A colony ship reaches its new system. | Designed, not built |
| `mission-completed` | The player finishes a mission. | Missions not built |
| `supernova` | A seeded supernova goes off. | Future, open in the design doc |

## Missions

A mission type is a template. The game fills in the giver, the target and the numbers from the seed when it makes an offer. Full worked example: `Missions/perishable-courier.txt`.

How a mission runs:

1. **Offer.** A station lists the offer in its comms menu (`offer-by: comms`), or the offer comes to the player unasked as a hail (`offer-by: hail`). A mission can allow both.
2. **Accept.** The player sends an acceptance back to the giver. It is a request with the light lag, like trade. The mission starts only when the giver's `accept-reply` reaches the ship. Any `deposit` is held when the acceptance is sent, the same way a trade order holds its credits.
3. **Track.** Active missions are listed on a Missions page of the ship readout (Tab), beside Ship, Trade, Pings and News.
4. **Finish.** When every objective is done, the reward comes back from the giver with the light lag, along with the `done-reply`. Failing or abandoning brings the `penalty` instead.

| Key | Repeat | Meaning |
|---|---|---|
| `weight` | no | Chance against other missions that fit, default 1. Seeded. |
| `needs-standing` | no | Least standing with the giver's faction before it is offered, such as `25%`. Default `0%`. |
| `offer-by` | yes | `comms` (listed in the station's comms menu) or `hail` (sent to the player unasked). At least one. |
| `offer` | yes | Required. Offer text. |
| `objective` | yes | Required. One of the objectives below. All must be done. |
| `target` | no | `here`, `station`, `station economy <id>`, `star`, optionally `within <n> ly`. Default `here`. |
| `deadline-days` | no | Leave out for no deadline. |
| `deadline-clock` | no | `giver` (the default, like loans) or `ship`. Use `ship` when the deadline is about the player's own trip, such as a perishable package that ages on the ship's clock. |
| `deposit` | no | Credits held when the player accepts. Returned with the reward on success, lost on failure. |
| `reward` | yes | `credits <n>` or `<min>-<max>`, `standing <n>%`, `standing <faction> <n>%`, `good <qty> <good>`, `influence` (writes the faction influence log). |
| `penalty` | yes | What failing or abandoning costs, in the same words as reward: `standing -<n>%`, `credits -<n>`, and so on. Leave out for no penalty beyond losing any deposit. |
| `accept-reply` | no | What the giver says when it hears the acceptance. |
| `done-reply` | no | What the giver says when the mission is done. |

### Mission objectives

| Objective | Meaning |
|---|---|
| `deliver <qty> <good>` | Bring goods the player sources themselves to the target. |
| `carry <qty> <good>` | The giver puts the goods in the player's hold when the mission starts, and the player takes them to the target. They age on the ship's clock like any cargo. Losing or selling them fails the mission. |
| `fetch <qty> <good>` | Buy at the target and bring them back to the giver. |
| `visit` | Come into contact with the target. |

## Comms

Each comms file is one line in the comms menu, except files with `answers`, which give other words for a line. The menu is built from these files, so the base game's options (landing permission, current prices, trade, people and services, station info) are ordinary files that a mod can change, replace or add to. Full worked example: `Comms/station-info.txt`.

| Key | Repeat | Meaning |
|---|---|---|
| `from` | yes | Which stations offer it. Leave out for every station. |
| `menu` | no | `root` (the first screen) or the id of a `submenu` option. Default `root`. |
| `order` | no | Its place in that menu, which is also its number key. |
| `action` | no | What picking it does: `reply` (send the request, show the reply text), `station-info` (who and what the station is, under the reply text), `prices`, `trade`, `docking` (answered with the reply text), `submenu`. Default `reply`. The other actions are built into the game; a file picks one and sets its words and numbers. |
| `charge` | no | Credits taken when the request is sent. Default 0. |
| `needs-range` | no | `true` if the ship must be within the autopilot standoff, like trade. Out of range the line is greyed out. Default `false`. |
| `needs-standing` | no | Least standing with the station's faction before the line shows, such as `25%`. Default `0%`. |
| `reply` | yes | The station's answer, for `reply`, `docking` and `station-info`. Text can use `{from}`, `{star}`, `{faction}` and `{you}`. |
| `answers` | no | The id of another line. This file is then not a line of the menu: it gives other words for that line's reply, at the stations its `from` lines allow. Works for lines with the action `reply`, `station-info` or `docking`. |
| `years` | no | With `answers` only: the years in which these words are used, by the station's clock, such as `110-150` (from the start of year 110 until the start of year 150). Whole years counted from the start of the game, like news dates, so 110 is the year the clocks show as 2110. Default: always. |
| `refuse-<reason>` | no | For `trade`: what the station says when it cannot fill an order. Reasons: `not-sold`, `no-stock`, `over-limit`, `not-bought`, `no-room`. |

How the menu is read:

- `CommsCatalog` (Core) reads the files. A line in a menu that is not a submenu goes on the first screen. A line with no order, or an order already taken, goes to the next free place. A menu holds nine lines, one per number key.
- If no comms file can be read at all, a built-in copy of the base game's menu is used, so comms always works.
- `CommsMenu` (Core) builds the first screen and the submenus from the lines. A line shows only at stations its `from` lines allow and with enough standing. A line that needs range is greyed out while the ship is too far away.
- An `answers` file changes only what a station says, never the menu. The station picks its words by the year in which the request reaches it, its `from` lines and the player's standing. If several files fit, those with the highest `needs-standing` win, and one of them is picked by station and day, so asking again the same day gives the same words.
- If `answers` names a line that does not exist, or one that has no reply of its own, the file is reported and becomes an ordinary line of the menu, because nothing is ever dropped.

## Hails

A hail is a message a station or ship sends the player unasked. Full worked example: `Hails/traffic-control.txt`.

### Hail kinds

`kind` is a label the message log uses to group and mark hails. The game's behaviour comes from the trigger and match lines, so a mod can add a kind just by using a new word. A kind the game does not know shows as a general message.

| Kind | For |
|---|---|
| `warning` | Hostile factions warning the player off, war zones, hazards. |
| `traffic` | Traffic control near a station: approach speed, where to hold. |
| `advert` | A station advertising its goods, services or missions to passing ships. |
| `beacon` | A repeating navigation signal: a station's name and position. |

Mission offers that arrive by hail are mission files with `offer-by: hail`, not hail files.

### Hail keys

| Key | Repeat | Meaning |
|---|---|---|
| `kind` | no | See above. Default `general`. |
| `weight` | no | Chance against other hails that fit at the same time, default 1. Seeded. |
| `trigger` | no | Required. `in-range` (the sender sees the ship come within `range`) or `repeat` (sent every `every-days` to any ship in range). |
| `range` | no | Required. A distance with its unit: `1 au`, `0.1 ly`. |
| `every-days` | no | For `repeat`: days between sends on the sender's clock. |
| `match` | yes | All must hold: `standing below <n>%` (at or below), `standing above <n>%` (over), `speed above <n> km/s` (the ship's closing speed), `war-zone`, `years <n>-<m>` (from the start of year n until the start of year m, counted from the start of the game, so 110 is the year the clocks show as 2110). Below and above split the scale with no gap, so `below 10%` is attack on sight and `above 10%` is everyone else. |
| `cooldown-days` | no | Not sent to the same ship again for this many days of the sender's clock. Default: once per approach. |
| `text` | yes | Required. The message. |

An `in-range` hail is late twice over: the sender sees the ship by its light, so it notices the ship late, and the hail then takes the light lag to come back. Close to a station both delays are tiny. Far out they are not.

### How hails are read and sent

- `HailCatalog` (Core) reads `Hails/*.txt` from the base game and the mods, folds in parents and fills any missing or bad value.
- `HailWatcher` (Core) runs every frame. It sends an `in-range` hail when the station sees the ship come within range, checks the whole path since the last frame so a fast ship cannot slip through, and holds the hail until its light reaches the ship. A `repeat` hail gives the latest send that has reached the ship, so a high time rate never floods the log, and only the first from each station is a new hail. Of the hails one station would send of one kind at once, one is picked by `weight`.
- `MessageLog` (Core) keeps every arrived message, dated on the sender's clock.
- `HailsScreen` and `HudPanels` (Game) only draw: the hail icon, the hails screen and the clickable sender names.

### Where hails show

Every hail shows on its own hails screen in the target panel. A small icon in the panel's corner marks unread hails and opens the screen when clicked. The hails screen is separate from comms, which is only about the station being talked to; Esc closes it, and opening comms closes it too. A hail never changes the target: the sender's name is clickable, and clicking it targets the sender.

A `repeat` hail (a beacon) is a hail only the first time a station's signal arrives. After that it updates silently: the same entry takes the newer date, with no new hail and no unread mark.

Price pings work the same way. The first price ping from each station on the player's list shows on the hails screen as a `price ping` (`PingNotices` in Core). Every later ping is a silent update on the Pings page.

Hail placeholders, as well as the common ones: `{speed}` (the ship's closing speed), `{standoff}` (the autopilot standoff distance), and `{good}` in an advert (a good the station sells, picked from the seed).

## Open decisions

1. What counts as big news.
2. Does news cause price shocks, or only report them?
3. Can the player learn of new stations from news (`station-founded`), or only by radar on arrival?
4. The default wait before a news ping when a news file gives no `delay-days`.
5. Which broadcasters exist at the start besides The Solar Herald.
6. The standing band edges and the terms of address in `Factions/default.txt` are a first draft.
