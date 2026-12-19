# Contact files: news, missions and channels

**Status: draft standard.** Nothing in the game reads these files yet. Some fields touch areas that the design doc lists as open. Those fields are marked **(proposal)** and need the maintainer's decision before code reads them. See "Open decisions" at the end.

This standard covers everything that reaches the player from someone else: news, mission offers and the routes they travel by. It follows the rules already used for goods and economies (`GoodsCatalog`), so that modders learn one format.

## Folders

```
Assets/StreamingAssets/
  Channels/   how a message travels: the monthly ping, a comms reply, a hail
  News/       news items: what happened, who reports it and what it says
  Missions/   mission types: an offer, what has to be done and the reward
  Goods/      (existing)
  Economies/  (existing)
  Mods/<mod>/Channels, News, Missions, Goods, Economies
```

A channel is a contact method. News and missions are content, and each one names the channels that can carry it. To add a new kind of contact, such as an advert or a personal message, add a folder with the same shared rules and the common fields below, and name its channels.

## Shared rules (the same as Goods and Economies)

- One definition per file, as lines of `key: value`. A `#` starts a comment.
- The file name is the id plus `.txt`. Ids are lower case, with words joined by `-`.
- A key can be repeated where this standard says so (like `affinity` and `suffix` today). Repeated text lines are joined in order.
- `parent: id` starts the definition as a copy of another of the same kind, from any file or mod. Only what the file states is different. Repeated keys that the child sets replace the parent's whole list, unless a key says otherwise. A parent can have a parent. A missing or circular parent is reported and ignored.
- Mod folders load in name order after the base files. A file whose id matches an earlier one replaces it.
- A bad line, an unknown key or a reference to an unknown id is reported in the load problems list and the definition is skipped. The game does not stop.
- Data folders hold definition files only. Explanations go in comments at the top of a file or in this document, never in a `README.txt` inside a data folder, because the loader would try to read it as a definition.

## Rules every contact follows (set by the design, not by files)

These come from the design guardrails, so no file can change them:

- **Light speed.** Every message travels at the speed of light from where the sender is when it sends. There is no speed key.
- **Dated.** Every message carries the date it was sent on the sender's own clock. News also carries the date the event happened, so the news page can be sorted by arrival or by event (issue #15).
- **No instant orders.** A reply to the player, such as accepting a mission, is a request with the light lag both ways, like trade today (`CommsLink`).
- **Time keeps running.** Nothing in a contact file can pause the game.

## Common fields (every news and mission file)

| Key | Repeat | Meaning |
|---|---|---|
| `id` | no | Required. Matches the file name. |
| `name` | no | Required. A short name for lists and debug output. |
| `parent` | no | Optional. See shared rules. |
| `channel` | yes | Required, at least one. The id of a channel that can carry this. |
| `from` | yes | Who can send it: `station`, `ship`, or `any`. Optional filters after it, in any order: `economy <id>`, `faction <id>`, `ship-kind <word>`. Example: `from: station economy mining`. Any line can match. |
| `weight` | no | How likely this is picked against others that fit, default `1`. Picks are seeded, as everything else is. |
| `needs-standing` | no | **(proposal)** The least standing with the sender's faction before it is offered, such as `needs-standing: 10`. The doc says standing gates services but sets no numbers. |

Text keys such as `headline`, `body` and `offer` can use placeholders, written in braces:

| Placeholder | Becomes |
|---|---|
| `{from}` | The sender's name (a station or ship). |
| `{star}` | The sender's star. |
| `{faction}` | The sender's owning faction, as of when it sent the message. |
| `{target}` | The mission's target station or star. |
| `{good}`, `{qty}` | A good's name and an amount, where the file names them. |
| `{credits}` | The credit reward. |
| `{deadline}` | The deadline as a date on the clock that the deadline runs on. |
| `{event-date}` | The date the event happened, on the sender's clock. |

An unknown placeholder is reported and left as written.

## Channels

| Key | Repeat | Meaning |
|---|---|---|
| `id`, `name`, `parent` | | As above. |
| `kind` | no | `broadcast` (sent to everyone on a schedule, like the monthly ping), `reply` (only answers a request from the player), or `direct` (sent to the player unasked, like a hail). |
| `sender` | yes | `station` or `ship`. Who can use this channel. |
| `every-days` | no | For a broadcast: days between sends on the sender's clock. A month is 28 days. |
| `range` | no | `galaxy`, `system`, or a distance with its unit: `0.5 ly`, `100 au`. Past this range the message is not received. Default `galaxy`. |
| `access` | no | `free`, `local` or `all`. `local` and `all` are the two subscription tiers in the design: the content can be read only with that station's subscription. Default `free`. |
| `charge` | no | Credits taken when the player sends a request on this channel. For `reply` channels. Default `0`. |

## News

A news item is sent out on a channel, usually the monthly ping, and explains something that happened.

| Key | Repeat | Meaning |
|---|---|---|
| Common fields | | As above. |
| `trigger` | no | The game event this reports. See the trigger list below. Required unless the file has an `effect`. |
| `match` | yes | Narrows the trigger: `good <id>`, `direction up` or `direction down`, `economy <id>`, `faction <id>`. All lines must match. |
| `importance` | no | **(proposal)** `big` or `normal`. The design says big news is free and leaves open what counts as big. Default `normal`. |
| `reach` | no | `system` or `galaxy`. Whether the item goes only to the sender's own system or out with the galaxy-wide ping. Default `galaxy`. |
| `headline` | no | Required. One line. |
| `body` | yes | Optional. Each line is a paragraph. |
| `effect` | yes | **(proposal)** For a news item that is itself the cause of a price shock rather than a report of one: `price <good> x<factor> fade-years <n>`, such as `effect: price food x1.6 fade-years 2`. The doc says news explains price shocks and does not yet say where shocks come from. |

Triggers, from what the design already has or plans:

| Trigger | Fired when | Design status |
|---|---|---|
| `price-shock` | A station's price for a good jumps beyond a threshold. | Planned ("news explains price shocks"). Shocks do not exist yet. |
| `border-change` | A station changes owning faction. | Designed ("news of a change travels with the pings"). Not built. |
| `station-founded` | A new station is founded by the settlement wave. | **(proposal)** The doc says the player finds new stations by arriving within radar range. News of a founding would be a second route, so it needs a decision. |
| `station-lost` | A station is destroyed or dies out. | Future (supernovae, missions). |
| `supernova` | A seeded supernova goes off. | Future, open in the doc. |

## Missions

A mission type is a template. The game fills in the sender, the target and the numbers from the seed when it makes an offer.

| Key | Repeat | Meaning |
|---|---|---|
| Common fields | | As above. The `channel` is how the offer reaches the player. |
| `offer` | yes | Required. The offer text, one paragraph per line. |
| `objective` | yes | Required, at least one. What the player must do. See the objective list below. All objectives must be done. |
| `target` | no | Where the objective points: `here` (the sender), `station`, `station economy <id>`, `star`, and optionally `within <n> ly`. Default `here`. |
| `deadline-days` | no | Days to complete. Leave out for no deadline. |
| `deadline-clock` | no | **(proposal)** `giver` or `ship`: which clock the deadline runs on. The doc settles the clock for loans (the lender's), perishables and subscriptions, but not for missions. Proposed default: `giver`, like loans. |
| `reward` | yes | What the player gets. See the reward list below. A reward is usually credits, but can be anything. |
| `penalty` | yes | **(proposal)** What failing or abandoning costs, in the same words as `reward`. |
| `accept-reply` | no | Text the sender sends back once it has heard the player accept. |
| `done-reply` | no | Text the sender sends back once the mission is done. |

Objectives (a first set, built only from systems that already exist):

| Objective | Meaning |
|---|---|
| `deliver <qty> <good>` | Sell or hand over the goods at the target. |
| `fetch <qty> <good>` | Buy at the target and bring them back to the sender. |
| `visit` | Come into contact with the target. |

Rewards and penalties:

| Line | Meaning |
|---|---|
| `credits <n>` | Credits. A range such as `credits 300-600` is rolled from the seed. |
| `standing <n>` | Standing with the sender's faction, which can be negative. |
| `standing <faction id> <n>` | Standing with a named faction. |
| `good <qty> <good>` | Goods into the hold. |
| `influence` | Writes to the faction influence log: the target station leans toward the sender's faction from the moment the mission is completed. This is the route the design names for missions pushing the faction map. |

A reward or penalty reaches the player as a message from the sender, with the light lag. It is not applied the moment the objective is done.

## Open decisions

These need the maintainer's decision before any code reads the matching field. Each one comes from the design doc's open questions or from issue #12 ("Still open: everything else").

1. Which clock a mission deadline runs on (`deadline-clock`).
2. What counts as big news, and whether there are several news channels (`importance`).
3. Where price shocks come from: an engine event that news reports, or a news event that causes the shock (`effect`).
4. Whether new stations can be learned from news (`station-founded`), given that discovery is meant to be by radar on arrival.
5. Standing thresholds for offers (`needs-standing`), and whether failure costs anything (`penalty`).
6. How the player accepts or declines a mission in the comms menu, and where open offers and active missions are listed (comms panel, ship readout, or both).
7. What a `direct` channel from a ship (a hail) looks like in play, since other ships are not built.
