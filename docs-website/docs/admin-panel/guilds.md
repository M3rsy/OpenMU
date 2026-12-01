---
title: Guilds
sidebar_position: 6.5
description: Browse the guilds, their members and alliances.
---

# Guilds

**Navigation:** *Guilds* — route `/guilds`

The guild pages are read-only: they show the guilds, their members and their
alliances. Guilds are created and managed in the game.

## Guild list

The header shows how many guilds are registered and how many alliances exist.
Below it, a statistic strip shows:

* **Guilds** — the number of guilds, with the number of alliances below it.
* **Members** — the number of members of all guilds.
* **Castle owner** — the guild which owns the castle, or *Unoccupied*. This tile
  is only shown when a game server of the same process provides the Castle
  Siege state (all-in-one deployment), like on the dashboard.
* **Average members** — the average number of members per guild.

The numbers are calculated when the page is opened.

The list shows the guilds ordered by name: the guild mark, the name with the
guild master and the number of members below it, the alliance, the score and
the number of members. The guild which owns the castle gets a **Castle owner**
badge. The search box above the list filters by guild name; the list is paged
and loaded on demand.

## Guild details

Clicking a guild opens its details at `/guild/{id}`. The header shows the guild
mark, the name, a **Castle owner** badge when the guild owns the castle, and the
guild master and the alliance: *Alliance master* when the guild heads an
alliance, or *Alliance with* and the master guild of its alliance. Both link to
the alliance page.

Below the header, tiles show the score, the number of members, the number of
members which are online, and the alliance. The guild notice follows, if the
guild has one.

The member table shows, for each member:

* the character with the login name of its account below it; the name links to
  the character editor of the account. The circle with the initials is green
  while the character is playing.
* the role: the guild master is highlighted in yellow, assistant and battle
  masters in blue.
* the character class, the level and the master level.
* the status: **Online** while the character is playing on a game server of the
  same process, otherwise **Offline**.

The online state is only known for game servers which run in the same process
as the admin panel; with a distributed deployment, all members are shown as
offline.

## Alliances

The alliance page at `/alliance/{id}` lists the guilds of an alliance with
their members and score; the master guild is marked as **Alliance master**.
