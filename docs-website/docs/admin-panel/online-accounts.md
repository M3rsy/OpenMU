---
title: Online accounts
sidebar_position: 6
description: See who is playing, disconnect players and stop offline sessions.
---

# Online accounts

**Navigation:** *Online accounts* — route `/logged-in`

This page answers the question "who is on my server right now?" and lets you kick
somebody.

## Header

The header shows the page title and the subtitle *Players currently connected to
game servers*. **Broadcast message** opens the global message form (the same one as
on the [Servers page](servers.md)) in a dialog, to send a message to all or one of
the running game servers. The button is only shown when the game servers run in the
same process as the admin panel (all-in-one deployment).

## Statistics

Four tiles summarize the current state:

| Tile | Meaning |
|---|---|
| Online now | The number of logged-in accounts, and on how many started game servers |
| Peak today | The highest number of online players since local midnight (server time zone), and when it was reached |
| Avg. session | The average duration of the current sessions |
| Offlevel & bots | The number of offline sessions and bots, if these features are active |

The peak combines the samples of the online player history of the
[dashboard](overview.md) (taken every 5 minutes) with the current count.
Session durations are measured by the admin panel itself: it checks the logged-in
accounts every minute and remembers when it first saw an account online. Both are
kept in memory only, so they start over when the admin panel restarts, and sessions
which were already running at that time are counted from the restart.

The statistics are updated when the page is opened and after an account was
disconnected or an offline session was stopped.

## Tabs

The tabs **Players**, **Offlevel Players** and **Bot Players** show their number of
entries. The offlevel and bot tabs only appear when the corresponding plugin is
active on an in-process game server.

## Connected players

The *Connected players* card lists every account which is currently logged in:

| Column | Meaning |
|---|---|
| Account | The login name, and since when the account is online (local time) |
| Character | The selected character with its class and level, its guild (linked to the guild page) and its party |
| Map | The map of the character and its coordinates |
| Server | The game server the account is playing on, with its id |
| IP address | The IP address of the connection — only shown when known |
| Session | How long the account is online |
| Actions | **Disconnect** — closes the connection of that account; **Network analyzer** — opens the captured traffic (all-in-one deployment only) |

Character details, map, coordinates and IP address are only available when the game
servers run in the same process as the admin panel; otherwise these cells show "—".

**Disconnect** is the tool of choice for a player who is misbehaving right now.
Combine it with a ban on the [Accounts page](accounts.md) if the player should not
come back.

## Active offline players

The *Offlevel Players* tab lists the **offline sessions** — players who left their
character in the game world without being connected, for example to keep a
personal store open.

| Column | Meaning |
|---|---|
| Account | The account of the offline session |
| Character | The character which stays in the game world |
| Server id | The game server the session runs on |
| Guild, Party | The guild and party of the character |
| Started at | When the offline session started (UTC) |
| Action | **Stop** — ends the offline session (operators only) |

Stopping an offline session removes that character from the game world, which
also closes its store.

## Bots

The *Bot Players* tab lists the bots with their character, server, guild, party
and start time.

:::tip[Player counts]
The total number of connections per server is shown on the
[Servers page](servers.md), including a total over all game servers.
:::
