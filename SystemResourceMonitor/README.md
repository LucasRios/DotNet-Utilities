# SystemResourceMonitor

> Windows system resource monitor — collects CPU, RAM, disk usage, and public IP via WMI and PerformanceCounters, then upserts the metrics into a central SQL Server table.

---

## Overview

A lightweight console application designed to run as a Windows Scheduled Task or Windows Service on every monitored machine. On each execution it:

1. Fetches the machine's **public IP** via `ipinfo.io` (used as the unique server identifier).
2. Collects **CPU load** via WMI `Win32_Processor.LoadPercentage`.
3. Calculates **RAM usage** via `PerformanceCounter("Memory", "Available MBytes")` and `ComputerInfo.TotalPhysicalMemory`.
4. Reads **disk size, used space, and free percentage** via WMI `Win32_LogicalDisk` (local fixed drives only).
5. Upserts a row in the `maquinasStatus` table (insert if new IP, update metrics if existing).

---

## Setup

1. Copy `App.config.example` → `App.config` and fill in your SQL Server connection string.
2. Create the `maquinasStatus` table if it doesn't exist:

```sql
CREATE TABLE maquinasStatus (
    IP          VARCHAR(50)   PRIMARY KEY,
    CPU         DECIMAL(5,2),
    RAM         DECIMAL(5,2),
    HDTotal     DECIMAL(10,3),
    HDUsado     DECIMAL(10,3),
    pctLivre    DECIMAL(5,2),
    DtAtualizacao DATETIME
);
```

3. Set up a Windows Scheduled Task to run the executable every few minutes.

---

## Configuration

Connection string is set in `App.config` (named connection `SYSEntities`):

| Field | Description |
|---|---|
| `data source` | SQL Server IP or hostname |
| `initial catalog` | System database name (e.g. `_SYS`) |
| `user id` / `password` | SQL Server credentials |

---

## Prerequisites

- .NET Framework 4.6.1+
- NuGet: `Microsoft.VisualBasic` (for `ComputerInfo.TotalPhysicalMemory`)
- NuGet: `System.Management` (for WMI queries)
- Windows only (WMI and PerformanceCounter are Windows-specific)

---

## Tech Stack

- .NET Framework 4.6.1
- WMI (`System.Management`) — CPU and disk metrics
- `System.Diagnostics.PerformanceCounter` — available memory
- `Microsoft.VisualBasic.Devices.ComputerInfo` — total physical memory
- Entity Framework 6 — database connection

## License

MIT
