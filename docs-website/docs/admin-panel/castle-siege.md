---
title: Castle Siege
sidebar_position: 7
description: The state of the weekly Castle Siege cycle, its registered guilds, taxes and schedule, and the administrative actions.
---

# Castle Siege

**Navigation:** *Castle Siege* — route `/castle-siege`

The page shows the runtime state of the [Castle Siege](../server-features/castle-siege.md)
event of one game server and lets administrators intervene. It's only available
when the admin panel and the game server run in the same process (all-in-one
deployment); otherwise the page explains that. When several game servers run
in the process, the selector above the content chooses one.

The page shows a snapshot: use **Refresh** to load the current state. The
subtitle names the map of the siege, as configured in the Castle Siege
configuration of the game configuration.

## Status

The first card summarizes the cycle:

- **Castle owner** — the owning guild (linked to its guild page) and its guild
  master ("Lord"), or *Unoccupied*.
- **Next battle** — the next start of the battle state (`Start`) according to
  the configured weekly schedule, in UTC, with a countdown. While the battle
  runs, the countdown shows the time until the battle state ends. If the
  schedule has no battle state, it shows *Not scheduled*.
- **Current phase** — a stepper of all siege states in their order: passed
  states are green, the current state is highlighted, upcoming states are gray.
  Below it, the start and end of the current state (UTC).

The primary **Skip to next phase** button forces the state which follows the
current one in the configured schedule (its tooltip names it). It's a shortcut
for the *Force state* action below and behaves the same way: the transition is
processed by the next Castle Siege timer tick. The button is hidden when the
current state isn't part of the schedule.

## Registered guilds

The table lists the castle owner and the guilds registered for the current
cycle. The badge in the header shows the current phase.

- **Guild** — the logo, the name (linked to the guild page) and the guild master.
- **Role** — *Defender* for the owner and the guilds of the owner's alliance,
  *Attacker* for all other registered guilds.
- **Alliance** — the alliance master guild, if the guild belongs to an alliance.
- **Marks** — the registered Marks of Lord, with a bar relative to the guild
  with the most marks.
- **Registration order** and **Status** (*Registered*, or *Guild deleted* when
  the guild doesn't exist anymore).
- **Remove** deletes a registration after a confirmation (only during a
  registration phase).

## Taxes and schedule

**Castle taxes** shows the current Chaos Machine and personal store tax rates,
the Land of Trials entrance fee and the accumulated tribute.

**Weekly schedule** lists the configured state transitions (day and time in the
server time zone, which is shown in the card header). The current state is
highlighted and the battle start is shown in red. The schedule is edited in the
Castle Siege configuration of the game configuration.

## Administration

The *Administration* card contains the actions; each one is recorded in the
audit log and reports its result as a notification:

- **Force state** requests a transition to any state.
- **Change owner** assigns the castle to a guild after a confirmation. This
  starts a new tenure and clears the previous taxes, tribute and Land of Trials
  access.
- **Clear registrations and reset to Idle1** after a confirmation.
- **Save taxes** sets the tax rates and the Land of Trials fee;
  **Clear tribute** clears the accumulated tribute after a confirmation.

Some actions are refused while the siege battle is running; the notification
explains why. The *NPC status* table at the bottom lists the configured siege
NPCs with their upgrade levels and health.
