# Contact files: news, missions, comms and hails

**Status: draft.** Nothing in the game reads these files yet. Fields marked **(proposal)** touch open design and need a decision before code reads them.

## Folders

```
Assets/StreamingAssets/
  Broadcasters/  the news networks the player subscribes to
  News/       news pings: anything that happened out there (price shocks, border changes, later supernovae)
  Missions/   mission types: an offer, what to do, the reward
  Comms/      options the player can ask the targeted station for over comms
  Hails/      messages sent to the player unasked, by a station or a ship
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
- Bad lines and unknown ids are reported and the definition is skipped.
- No `README.txt` in data folders, since the loader would read it as a definition. Explanations go in file comments or here.

## Fixed by the design (no file can change these)

- Everything travels at light speed from where the sender is when it sends.
- All news comes from a broadcaster. Each broadcaster has an AI in every station, which collects the news where it happens and sends it out as a news ping.
- A news ping goes out a random time after the event (the AI packaging it), picked from the seed so it is the same every game.
- Everything is dated on the sender's clock. News also carries when the event happened (issue #15: sort by arrival or by event).
- Any reply from the player is a request with the light lag both ways.
- Nothing pauses the game.

## Common fields

| Key | Repeat | Meaning |
|---|---|---|
| `id`, `name` | no | Required. |
| `parent` | no | Optional. Missions, comms and hails only: news files do not use it. |
| `from` | yes | `station`, `ship` or `any`, then optional filters: `star <name>`, `economy <id>`, `faction <id>`, `ship-kind <word>`. |

Placeholders in text: `{network}` (the broadcaster's name), `{from}`, `{star}`, `{faction}`, `{target}`, `{good}`, `{qty}`, `{credits}`, `{deadline}`, `{event-date}`.

## Broadcasters

| Key | Repeat | Meaning |
|---|---|---|
| `id`, `name` | no | Required. |
| `promo` | yes | A call to action shown under big news for a player who is not subscribed, such as `This news brought to you by {network}. Subscribe for more.` One line is picked from the seed for each item. |

Everything else about a broadcaster is open (see the end).

## News

`from` is the station where the event happens. The broadcaster's AI there sends the ping.


| Key | Repeat | Meaning |
|---|---|---|
| `trigger` | no | Required. What makes the news happen. See the trigger list below. |
| `at` | no | For `scheduled`: the date on the sender's clock, as `year:month:day`. |
| `after` | no | For `after`: the id of another news item, then an optional wait, such as `after: sol-helios-lattice 100 years`. |
| `match` | yes | Narrows the trigger: `good <id>`, `direction up/down`, `economy <id>`, `faction <id>`, `faction founding` (the station's owner is still its founder). |
| `delay-days` | no | **(proposal)** The range for the random wait between the event and the news ping, on the sender's clock: `delay-days 1-30`. |
| `network` | no | Required. The id of the broadcaster that sends it. Only its subscribers hear it, unless it is big news. |
| `reach` | no | `system` or `galaxy`. Default `galaxy`. |
| `importance` | no | `big` or `normal`. Big news lands in every player's news box, subscribed or not, with one of the broadcaster's `promo` lines under it. Normal news reaches subscribers only. What counts as big is open. Default `normal`. |
| `headline` | no | Required. |
| `body` | yes | Paragraphs. |
| `effect` | yes | **(proposal)** A shock this news causes: `price <good> x<factor> fade-years <n>`. |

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

| Key | Repeat | Meaning |
|---|---|---|
| `weight` | no | Chance against other missions that fit, default 1. Seeded. |
| `needs-standing` | no | **(proposal)** Least standing with the sender's faction before it is offered. |
| `offer-by` | yes | **(proposal)** `comms` (listed when the player asks the station) or `hail` (sent unasked). |
| `offer` | yes | Required. Offer text. |
| `objective` | yes | Required. `deliver <qty> <good>`, `fetch <qty> <good>`, `visit`. All must be done. |
| `target` | no | `here`, `station`, `station economy <id>`, `star`, optionally `within <n> ly`. Default `here`. |
| `deadline-days` | no | Leave out for no deadline. |
| `deadline-clock` | no | **(proposal)** `giver` or `ship`. |
| `reward` | yes | `credits <n>` or `<min>-<max>`, `standing <n>`, `standing <faction> <n>`, `good <qty> <good>`, `influence` (writes the faction influence log). |
| `penalty` | yes | **(proposal)** Same words as reward. |
| `accept-reply`, `done-reply` | no | What the sender says back. Arrives with the light lag. |

## Comms

| Key | Repeat | Meaning |
|---|---|---|
| `menu` | no | Where it shows: `root` or `people`. |
| `charge` | no | Credits taken when sent. Default 0. |
| `needs-range` | no | `true` if the ship must be within the autopilot standoff, like trade. Default `false`. |
| `reply` | yes | The station's answer. |

Trade, prices and docking already exist in code. Whether they move into files is open.

## Hails

| Key | Repeat | Meaning |
|---|---|---|
| `weight` | no | Chance against other hails that fit, default 1. Seeded. |
| `trigger` | no | What makes the sender hail: `in-range` for now. |
| `range` | no | A distance with its unit: `0.1 ly`, `100 au`. |
| `text` | yes | The message. |

## Open decisions

1. Which clock a mission deadline runs on.
2. What counts as big news.
3. Does news cause price shocks, or only report them?
4. Can the player learn of new stations from news (`station-founded`), or only by radar on arrival?
5. Standing thresholds for offers, and whether failing a mission costs anything.
6. How the player accepts a mission, and where active missions are listed.
7. What hails are for in play.
8. How long the random wait before a news ping can be, and whether each news file sets its own range or one range covers all news.
9. Broadcasters: what a subscription costs, which clock it runs on, what each one covers, and which broadcasters exist.
