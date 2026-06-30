# RijndaelEncryption

> Rijndael-256 (AES-256) token generator — encrypts and decrypts strings using the same algorithm as SQL Server CLR extensions, enabling cross-system token exchange between .NET and T-SQL.

---

## Overview

Generates encrypted tokens for deep-link authentication and secure data exchange between .NET applications and SQL Server CLR functions. The token format is:

```
<database>;<server_ip>;<timestamp>;<user_id>
```

Tokens encrypted here can be decrypted inside SQL Server stored procedures using a matching CLR function, and vice-versa — no additional service call needed.

---

## How It Works

1. Reads active connections from the `INTEGRADORES` hub database (Entity Framework).
2. For each connection, opens the client database and iterates active users.
3. Generates a time-stamped token and encrypts it with AES-256.
4. Saves the token back to the user record (`tokenexterno` column).

The encryption key and IV are the same values used by the companion SQL Server CLR function, ensuring tokens are interoperable across both platforms.

---

## Configuration

Set the required environment variables before running:

| Variable | Description |
|---|---|
| `SQL_PASSWORD` | SQL Server `sa` password |
| `RIJNDAEL_CRYPTO_KEY` | *(optional)* Base64-encoded 32-byte AES key. Defaults to the built-in key if not set. |
| `RIJNDAEL_IV` | *(optional)* Comma-separated 16 hex bytes for the IV, e.g. `0x50,0x08,...` |

Copy `App.config.example` → `App.config` and fill in your SQL Server IP and database name.

```bash
# Windows
set SQL_PASSWORD=your_sql_password
set SQL_SERVER=192.168.1.100

# Run
RijndaelEncryption.exe
```

---

## Encryption Details

| Property | Value |
|---|---|
| Algorithm | Rijndael / AES |
| Key size | 256 bits (32 bytes) |
| IV size | 128 bits (16 bytes) |
| Output | Base64-encoded cipher text |
| Compatibility | SQL Server CLR `RijndaelManaged` implementation |

---

## Tech Stack

- .NET Framework 4.8
- `System.Security.Cryptography.RijndaelManaged`
- Entity Framework 6

## License

MIT
