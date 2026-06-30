# NFe-XMLImporter

> Brazilian NF-e (Nota Fiscal Eletrônica) XML importer — validates authorization, deduplicates by access key, and imports electronic invoice data into a SQL Server database.

---

## Overview

Scans one or more local folders for NF-e XML files and imports them into the client database. Each file goes through:

1. **Authorization check** — must contain a valid `protNFe/infProt/nProt` (authorization protocol).
2. **CNPJ validation** — the emitter's CNPJ must exist in the `Lojas` table (the invoice belongs to a known store).
3. **Deduplication** — the NF-e access key (`chNFe`) must not already exist in `SAIDASITENS`.
4. **Schema mapping** — reads the `XMLSAIDASITENS` table structure as a DataTable column template.

---

## Usage

```bash
SWXMLImporter.exe <ip_client> <db_client> <ip_integrator> <db_integrator> <xml_folders> [keep_open]
```

| Argument | Description |
|---|---|
| `ip_client` | SQL Server IP for the client (destination) database |
| `db_client` | Client database name |
| `ip_integrator` | SQL Server IP for the integrator (hub) database |
| `db_integrator` | Integrator database name |
| `xml_folders` | Semicolon-separated list of folders containing `.xml` files |
| `keep_open` | Pass `1` to pause on errors (useful for manual runs) |

**Example:**
```bash
set SQL_PASSWORD=your_password
SWXMLImporter.exe 192.168.1.100 client_db 192.168.1.200 hub_db "C:\NFe\entrada;D:\NFe\backup" 1
```

---

## Configuration

The SQL Server `sa` password is read from the `SQL_PASSWORD` environment variable — it is never hardcoded or stored in configuration files.

```bash
set SQL_PASSWORD=your_sql_password
```

Copy `App.config.example` → `App.config` for Entity Framework metadata references.

---

## Debug Logging

To enable detailed logging, create a file named `swsql` in the working directory:

```bash
echo. > swsql
```

Logs are appended to `SWService.txt`.

---

## Tech Stack

- .NET Framework 4.6.1
- LINQ to XML (`System.Xml.Linq`)
- Entity Framework 6
- NF-e XML schema (ABRASF standard)

## License

MIT
