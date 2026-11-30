---
title: Audit history
description: The timeline of every change made through the admin panel, with filters, a diff of the changed values and an export.
---

# Audit history

**Navigation:** *Audit history* — route `/audit` (administrators only)

Every administrative action of the admin panel, the MCP server and the API is
recorded before it runs. The page shows these records as a timeline, newest
first. Only administrators can open the page or download its export; for every
other user the audit data stays hidden.

Pending entries have an unknown outcome. Check the current state before retrying
such an action.

## Filters

The toolbar above the timeline narrows the shown entries:

- **Search changes…** matches the user, the operation, the arguments, the
  result and the outcome. Press Enter or leave the field to apply it.
- **All users** selects the entries of one user.
- **All entities** selects the entries of one entity, which is the first part of
  the operation name, e.g. *accounts* for `accounts_set_state` or
  *castle siege* for `castle_siege_set_owner`.
- The period selects the entries of the **last 24 hours**, the **last 7 days**,
  the **last 30 days** or **all** entries (the default).

The filters search the newest 5000 entries. When more entries match the period,
a note says so; choose a shorter period to see older changes.

## Timeline

The entries are grouped by day (in UTC), e.g. *TODAY · NOV 30*,
*YESTERDAY · NOV 29* and then the dates. Each entry shows:

- an icon for the kind of the action: a pencil for changes, a plus for
  created or added things, a trash can for deletions and a shield for actions
  which change access, like bans, account states or passwords;
- who did what to which entity, and the time (UTC) on the right;
- the operation name, the front end (`panel`, `mcp` or `api`) and the outcome
  (*Succeeded*, *Failed*, *Refused* or *Pending*);
- the changed values, when the entry stores them: the old value in red and
  struck through, an arrow, and the new value in green. Configuration,
  character, plugin and money rate changes store their old and new values.
  Other actions, like a ban or a server message, only store their arguments;
  for these, the arguments are shown as `name=value` chips instead;
- **Details**, which expands the stored arguments and result as raw JSON.

At most 50 entries are shown per page; the pager below the timeline switches
between the pages.

## Statistics

The column on the right counts the entries of the last 7 days:

- **Last 7 days** shows the number of changes per user, with a bar relative to
  the most active user.
- **By entity** shows the number of changes per entity.

## Export

**Export log** downloads the entries which match the current filters as a CSV
file; **JSON** downloads them as a JSON file. Both contain the start and
completion time (UTC), the user, the front end, the operation, the entity, the
outcome, and the stored arguments and result. Values which a spreadsheet would
run as a formula are prefixed with `'`.

The export is available at `admin/audit/export` with the optional query
parameters `search`, `user`, `entity`, `period` (`Last24Hours`, `Last7Days`,
`Last30Days` or `All`) and `format` (`csv` or `json`). It requires the
administrator role, like the page.

Agents read the same records through the `audit_list` MCP tool; see
[MCP](./mcp.md).
