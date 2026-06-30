# TelegramBot

> Database-driven Telegram bot — bot commands, menus, and SQL queries are stored in SQL Server tables, enabling non-technical users to update bot flows through an admin panel without redeployment.

---

## Overview

Rather than hardcoding conversation flows in code, this bot reads all of its logic from database tables (`SysBotComandos`, `SysBotComandos_VND`, `SysBotComandos_CF`). Each table row defines:

- A **TAG** (trigger keyword from the user)
- A **COMANDO** (optional SQL to execute)
- A **DESCRICAOSQL** (optional SQL to populate `{PLACEHOLDERS}` in the response text)
- A **TEXTO / TEXTO2 / TEXTO3** (response templates)
- A **TAGSEGUINTE** (auto-chain to the next command after sending the response)

This lets a business team maintain bot scripts in the database instead of source code.

---

## User Type Routing

The bot serves three different audiences from the same token:

| `SYSBOTUSUARIOS.TIPO` | Command table | Audience |
|---|---|---|
| Default | `SysBotComandos` | Internal users |
| 5 | `SysBotComandos_VND` | Salesperson view |
| 10 | `SysBotComandos_CF` | End-customer view |

---

## Configuration

| Environment Variable | Description |
|---|---|
| `TELEGRAM_BOT_TOKEN` | Bot API token from [@BotFather](https://t.me/BotFather) |
| `SQL_PASSWORD` | SQL Server `sa` password |

```bash
set TELEGRAM_BOT_TOKEN=123456789:ABCDEF...
set SQL_PASSWORD=your_sql_password
```

Connection strings for client and integrator databases are built at runtime from parameters passed per-message — no static connection string is needed.

---

## Database Schema

Minimum tables required:

| Table | Purpose |
|---|---|
| `SysBotComandos` | Default command tree |
| `SysBotComandos_VND` | Salesperson command tree |
| `SysBotComandos_CF` | End-customer command tree |
| `SYSBOTUSUARIOS` | Registered bot users (Telegram ID → user mapping) |
| `SysBotPar` | Stored parameter values per user session |
| `SYSBOTUSUARIOS_TAGSEGUINTE` | Pending tag for "Continuar" (PC) flow |
| `TELEGRAM_LOG` | Interaction audit trail |
| `ClientesGrupos` | Client group mapping |

---

## Key Patterns

**Parameter substitution** — `:PAR_<name>` tokens in SQL are resolved from `SysBotPar` before execution, enabling multi-step data collection across messages.

**Menu chaining** — `TAGSEGUINTE1/2/3` auto-chains to the next command after a response is sent. Conditional branching uses a `TAGSEGUINTE` column returned by the SQL query.

**Dynamic content** — `COMANDODECIDE` is an optional SQL gate per menu item; if it returns no rows, the item is hidden from the menu.

---

## Tech Stack

- .NET Framework 4.6.1
- [Telegram.Bot](https://github.com/TelegramBots/Telegram.Bot) NuGet package
- Entity Framework 6
- SQL Server (client + integrator databases)

## License

MIT
