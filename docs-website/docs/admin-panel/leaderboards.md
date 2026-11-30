---
title: Leaderboards
sidebar_position: 6
description: The best characters of the mini games and by level, with a podium and a CSV export.
---

# Leaderboards

**Navigation:** *Leaderboards* — route `/leaderboards`

The page shows the top results across all game servers. The tabs above the
ranking select what is ranked:

- **One tab per mini game type**, like Blood Castle, Devil Square and Chaos
  Castle. All levels of a type (e.g. Blood Castle 1 to 8) are combined. For each
  character it shows the sum of the scores, the best score of a single game and
  the number of played games, ordered by the sum of the scores. The period
  selector on the right limits the counted games to the last 7 or 30 days.
- **Characters by level** ranks the characters by resets, then master level,
  then level — the same ranking as the one of the website API and the Discord
  bot. It has no period.

The 100 best characters are shown; characters of bots and template accounts are
not ranked (in *Characters by level*, game masters aren't ranked either).

## Podium and list

The best three characters stand on a podium: the first place in the middle,
highlighted in gold, the second (silver) on the left and the third (bronze) on
the right. Each place shows the character's initials, its name, its class and —
if it is a member of one — its guild, and the key values of the ranking: total
score, best score and games of a mini game, or level, master level and resets.
On narrow screens the places are stacked in rank order.

The characters from the fourth place on are listed in the *Rankings 4 – N*
table below. When nothing is ranked yet, the page says so instead.

## Export

**Export** downloads the currently shown ranking — the selected tab and period —
as CSV file (UTF-8). The columns are `Rank`, `Character` and `Class`, followed by
`TotalScore`, `BestScore` and `Games` for a mini game, or `Resets`, `MasterLevel`
and `Level` for *Characters by level*. The button is disabled while the ranking
is empty. Like the page, the export only needs the viewer role.

## Which mini games have a leaderboard

A mini game only has a leaderboard when it saves its results: enable
*Save Ranking Statistics* of the mini game definition in the
[game configuration](game-configuration.md). In a freshly initialized database,
this is the case for Blood Castle, Devil Square and Chaos Castle. Without any
such mini game, the page opens *Characters by level*. Agents read the mini game
leaderboards with the `minigames_leaderboard` [MCP tool](mcp.md).
