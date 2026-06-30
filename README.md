# DotNet-Utilities

> A collection of small, focused .NET utility tools for common file and document processing tasks.

![.NET Framework](https://img.shields.io/badge/.NET_Framework-4.6.1-512BD4?style=flat-square)
![Language](https://img.shields.io/badge/Language-C%23-239120?style=flat-square)
![License](https://img.shields.io/badge/License-MIT-blue?style=flat-square)

---

## Overview

Three standalone console utilities for common file processing tasks that come up repeatedly in .NET backend workflows — encoding files for API transport, bulk-searching source code, and generating PDFs from HTML. Each project is self-contained and requires no external service.

---

## Projects

| Project | Description | Key Technology |
|---|---|---|
| [Arquivobase64](#arquivobase64) | Converts any file to a Base64 data URI string | `System.IO`, `Convert.ToBase64String` |
| [BuscaPalavrasEmArquivos](#buscapalavrasemarquivos) | Keyword search across a directory tree, exports results to CSV | `HashSet`, `Directory.GetFiles`, LINQ |
| [GerarPDF](#gerarpdf) | Converts HTML content to PDF using a headless Chromium browser | `PuppeteerSharp`, async/await |
| [RijndaelEncryption](RijndaelEncryption/) | AES-256 token generator — encrypts strings compatible with SQL Server CLR functions | `RijndaelManaged`, Entity Framework 6 |
| [NFe-XMLImporter](NFe-XMLImporter/) | Brazilian NF-e (electronic invoice) XML importer with authorization validation and deduplication | LINQ to XML, Entity Framework 6 |
| [SystemResourceMonitor](SystemResourceMonitor/) | Windows resource monitor — collects CPU, RAM, disk usage via WMI and upserts to SQL Server | WMI, PerformanceCounter, Entity Framework 6 |
| [PowerPoint](PowerPoint/) | Server-side PowerPoint report generator — fills slide placeholders from SQL queries and embeds chart images | Office Interop, Entity Framework 6 |
| [TelegramBot](TelegramBot/) | Database-driven Telegram bot — command flows stored in SQL Server, updated without redeployment | Telegram.Bot, Entity Framework 6 |

---

## Arquivobase64

**Purpose:** Reads a file from disk and outputs a Base64-encoded data URI string — useful for embedding files directly in HTML, JSON payloads, or API requests.

**How to use:**

1. Open `Program.cs` and set `filePath` to the path of the file you want to encode
2. Run the project
3. The output is written to `arquivo_base64.txt` in the current directory

**Supported MIME types:**

| Extension | MIME Type |
|---|---|
| `.txt` | `text/plain` |
| `.jpg` | `image/jpeg` |
| `.png` | `image/png` |
| `.pdf` | `application/pdf` |
| `.html` | `text/html` |
| `.csv` | `text/csv` |
| Other | `application/octet-stream` |

**Output format:**
```
data:{mime-type};base64,{base64-encoded-content}
```

---

## BuscaPalavrasEmArquivos

**Purpose:** Searches a folder (and all subfolders) for occurrences of keywords defined in a `.txt` file. Outputs a CSV with each keyword/file pair, and flags keywords that were not found anywhere.

**How to use:**

1. Open `Program.cs` and set the two configuration variables at the top of `Main()`:
   - `pastaDestino` — root folder to search recursively
   - `caminhoPalavras` — path to a `.txt` file with one keyword per line
2. Run the project
3. Results are saved to `resultado_resultado_bd_padrao.csv` inside `pastaDestino`

**CSV output format:**
```
keyword;C:\path\to\file.cs
keyword;C:\path\to\another.cs
keyword;nenhum arquivo encontrado
```

**Features:**
- Case-insensitive matching
- Deduplicates keywords automatically (uses `HashSet`)
- Skips blank lines in the keywords file
- Handles unreadable files gracefully (logs error and continues)
- Reports keywords not found in any file

---

## GerarPDF

**Purpose:** Converts HTML content to a PDF file using PuppeteerSharp (headless Chromium). Accepts the HTML file path and the output PDF path as command-line arguments.

**Prerequisites:**

Install NuGet packages:
```
PuppeteerSharp 6.2.0
```

Chromium must be present in the `GerarPDF\` subdirectory of the working directory. To download it, uncomment the `DownloadAsync` line in `Program.cs`.

**How to use:**

Run from the command line:
```bash
GerarPDF.exe "C:\path\to\input.html" "C:\path\to\output"
# PDF will be saved as: C:\path\to\output.pdf
```

**How it works:**

1. Reads the HTML file content into a string
2. Launches Chromium in headless mode
3. Opens a new browser page and sets the HTML as its content
4. Waits 10 seconds for the page to fully render (includes fonts, images, etc.)
5. Exports the page as a PDF to the specified output path
6. Closes the browser

---

## Getting Started

**Prerequisites:** .NET Framework 4.6.1 and Visual Studio 2019+

```bash
# Clone and open in Visual Studio
git clone https://github.com/LucasRios/DotNet-Utilities.git

# Or build from the command line (requires .NET SDK)
cd GerarPDF\GerarPDF
dotnet restore
dotnet build
```

For `GerarPDF`, run `NuGet Restore` in Visual Studio to download `PuppeteerSharp` before building.

## Requirements

- .NET Framework 4.6.1
- Visual Studio 2019+ (or any compatible IDE)
- NuGet restore for `GerarPDF` project (`PuppeteerSharp` and dependencies)

## License

MIT
