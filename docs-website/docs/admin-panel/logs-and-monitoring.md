---
title: Logs and monitoring
sidebar_position: 12
description: Read the server logs and reach the metrics and tracing tools.
---

# Logs and monitoring

Where the logs are depends on how the server is hosted. The navigation menu shows
the entries which fit your deployment.

## Log files (all-in-one)

**Navigation:** *Inspect → Log files* — route `/logfiles`

In the all-in-one deployment (and when running from source), the admin panel
shows the log files of the server process itself.

### The file list

The **Log files** card on the right lists the log files with their last change
time and size, newest first. The server starts a new file every day (and when a
file gets too large). The **reload** button refreshes the list. Clicking a file
shows it in the console; the selected file is highlighted. When the page opens,
the newest file is selected.

### The console

The console shows the tail of the selected file. Each entry is split into its
time, its level (`INF`, `WRN`, `ERR`, `DBG`, …, colour-coded), its source (the
short name of the logger; hover it for the full name) and its message. Error
entries have a red background. Lines without an own header, like the lines of a
stack trace, belong to the entry above and take over its level. The header shows
the file name and the number of entries shown.

| Control | Effect |
|---|---|
| **Pause stream** / **Resume stream** | Stops or continues appending new log entries as they are written. It's on by default; resuming catches up with what was written meanwhile. |
| **Download** | Downloads the whole selected file, e.g. for a bug report |
| **Search messages…** | Shows only the lines which contain your text (case-insensitive) |
| **All / Info / Warning / Error** | Shows only the entries of that level (*Error* includes fatal entries) |
| **Refresh** | Re-reads the file now |
| **Scroll to bottom** | Jumps to the newest entry |

While the stream is running, the toolbar shows **Live · N lines/min** — the
number of entries with a time stamp within the last minute. The footer shows how
many lines are displayed out of how many were read — the viewer reads the tail of
the file (at most 300 lines), not the whole file, so a very large log stays fast.

The **Last hour** card counts the info, warning and error entries with a time
stamp within the last hour. It only counts the lines which were read, so on a
busy server it may cover less than an hour. If the file has no time stamps (a
custom output template), it counts all read entries instead and says so.

### Configuring what is logged

**Navigation:** *Inspect → Logging Configuration* — route
`/logging-configuration`
(administrators only)

Logging is configured in `appsettings.json` with
[Serilog](https://github.com/serilog/serilog-settings-configuration). In the
all-in-one deployment, you can edit it in the admin panel instead of editing the
file. The page shows the path of the file it edits, and offers two tabs:

| Tab | Effect |
|---|---|
| **Log Levels** | The default minimum level, and a table of levels per source. A source is the name of a logger — usually the full name of a class, like `MUnique.OpenMU.ConnectServer.ClientListener` — or a namespace like `MUnique.OpenMU.GameLogic`, which covers all loggers in it. The most specific source wins. |
| **Advanced (JSON)** | The whole `Serilog` section of the file, for everything the table doesn't cover, like sinks, output templates or filters. Invalid JSON is rejected. |

![Log levels of the logging configuration](/img/admin-panel/logging-configuration-levels.png)

![Advanced JSON editor of the logging configuration](/img/admin-panel/logging-configuration-json.png)

**Save** writes the file; the rest of `appsettings.json` stays as it is (comments
in it are lost, though). The server watches the file, so a changed level of the
default or of an existing source applies at once — no restart needed. A newly
added or removed source and everything else in the `Serilog` section take effect
after the next restart. Settings from environment variables or an
`appsettings.<Environment>.json` file override the file, so changing them here
has no effect.

In a docker container, the file lives inside the container: mount it as a
volume, if a change should survive recreating the container.

The server makes good use of log scopes, so you can configure it to log only the
actions of certain players, of a certain server, or of a certain logger. See
[Startup parameters](../deployment/startup-parameters.md#logging).

### Grafana (all-in-one, optional)

When the all-in-one deployment runs with its optional monitoring stack (with
[nginx](../deployment/all-in-one.md#optional-monitoring-with-grafana) or
[Traefik](../deployment/all-in-one-traefik.md#optional-monitoring-with-grafana)),
the server additionally exports its logs, metrics and traces, and the navigation
menu shows the Grafana entries described below next to the log files.

## Distributed deployment

In a [distributed deployment](../deployment/distributed.md), the subsystems run
in their own containers and their logs are collected centrally. The navigation
menu therefore links to the tools instead of showing a log file page:

| Menu entry | Tool | What it is for |
|---|---|---|
| **Logs** | Grafana / Loki | Search the log entries of all containers |
| **Metrics** | Grafana dashboards (Prometheus) | Player counts, resource usage, throughput |
| **Tracing** | Grafana / Tempo | Follow one request through the subsystems |

All subsystems send their logs, metrics and traces with
[OpenTelemetry](https://opentelemetry.io/) (OTLP) to one backend container, which
is part of the distributed docker compose file. Grafana is served by the same
reverse proxy as the admin panel, under `/grafana/`.

Grafana uses the admin panel login: without being signed in to the admin panel,
you're sent to its login page first, and signing out of the admin panel signs you
out of Grafana, too. The role of the admin panel user decides what you may do in
Grafana:

| Admin panel role | Grafana role |
|---|---|
| Administrator | Admin |
| Operator | Editor |
| Viewer | Viewer — can still search logs and traces |

This applies to the optional Grafana of the all-in-one deployment as well.
Like the admin panel itself, Grafana is reachable without a login until the
[first user](authentication.md#the-first-user) exists.

## What to include in a bug report

If you report a problem in
[an issue](https://github.com/MUnique/OpenMU/issues) or on
[Discord](https://discord.gg/2u5Agkd), the useful parts are:

* the OpenMU version or docker image tag, and the deployment you use,
* the game version the database was initialized with,
* the log around the time of the problem — download the file rather than
  copying a screenshot of it,
* what you did in the client or panel right before it happened.
