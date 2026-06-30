# PowerPoint

> Server-side PowerPoint report generator — fills slide placeholders from SQL query results and embeds dynamically rendered chart images.

---

## Overview

A console application that generates PowerPoint files programmatically from a template, driven entirely by SQL data. It uses Microsoft Office Interop to:

- **Duplicate slide templates** — identifies slides by an IDENT tag in the notes field and duplicates them for multi-record reports.
- **Fill text placeholders** — replaces `{KEY}` tokens in text shapes with values from SQL queries.
- **Embed chart images** — calls an external chart-rendering service, downloads the PNG, and swaps the chart shape with the rendered image.

This pattern produces pixel-perfect PowerPoint reports without requiring PowerPoint on the end user's machine — only on the server that generates them.

---

## Architecture

```
Main(args)
  └─ ExecutaComando(conexao, ident, codperiodo, ...)
       ├─ SQL query → routes to:
       │    ├─ duplicaSlides(ident, total)
       │    ├─ PreencheSlide(ident, chave, valor)
       │    └─ PreencheGrafico(ident, identgrafico, codpptitem, ...)
       │         └─ HTTP GET → chart PNG → AddPicture to slide
       └─ saves output .pptx
```

---

## Usage

```bash
set SQL_SERVER=192.168.1.100
set SQL_PASSWORD=your_sql_password
set PPT_BASE_PATH=C:\PowerPoint\
set PPT_CHART_URL=https://your-chart-service.example.com/chart

PowerPoint.exe <connection_string> <ident_ppt> <codperiodo> [additional_args...]
```

| Argument | Description |
|---|---|
| `connection_string` | Client database name (used to build the connection) |
| `ident_ppt` | PowerPoint template identifier (matches the IDENT tag in slide notes) |
| `codperiodo` | Period code for the report (passed to SQL queries) |

---

## Configuration

| Environment Variable | Description |
|---|---|
| `SQL_SERVER` | SQL Server IP address or hostname |
| `SQL_PASSWORD` | SQL Server `sa` password |
| `PPT_BASE_PATH` | Base folder for template files and output |
| `PPT_CHART_URL` | URL of the chart image generation service |

Copy `App.config.example` → `App.config` and fill in your SQL Server details.

---

## Prerequisites

- .NET Framework 4.8
- Microsoft Office installed on the server (for `Microsoft.Office.Interop.PowerPoint`)
- Entity Framework 6

## License

MIT
