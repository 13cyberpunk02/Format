<h1 align="center">Format</h1>

<p align="center">
  <a href="README.md">Русский</a> · <b>English</b>
</p>

<p align="center">
  An internal drawing-print service: upload a PDF, get the sheets out of the plotter and the MFP,<br>
  laid out on the roll with the least paper used.
</p>

<p align="center">
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white">
  <img alt="C#" src="https://img.shields.io/badge/C%23-14-239120">
  <img alt="EF Core" src="https://img.shields.io/badge/EF_Core-PostgreSQL-512BD4?logo=dotnet&logoColor=white">
  <img alt="Angular 22" src="https://img.shields.io/badge/Angular-22-DD0031?logo=angular&logoColor=white">
  <img alt="TypeScript 6" src="https://img.shields.io/badge/TypeScript-6-3178C6?logo=typescript&logoColor=white">
  <img alt="Taiga UI 5" src="https://img.shields.io/badge/Taiga_UI-5-FF7043">
  <img alt="Tailwind CSS 4" src="https://img.shields.io/badge/Tailwind_CSS-4-06B6D4?logo=tailwindcss&logoColor=white">
</p>
<p align="center">
  <img alt="PostgreSQL 17" src="https://img.shields.io/badge/PostgreSQL-17-4169E1?logo=postgresql&logoColor=white">
  <img alt="SeaweedFS" src="https://img.shields.io/badge/SeaweedFS-S3-2E8B57">
  <img alt="CUPS" src="https://img.shields.io/badge/CUPS-IPP-555555?logo=linux&logoColor=white">
  <img alt="PDFium" src="https://img.shields.io/badge/PDFium-Canon_driver-555555">
  <img alt="Windows service" src="https://img.shields.io/badge/Windows-service-0078D4?logo=windows&logoColor=white">
  <img alt="Docker Compose" src="https://img.shields.io/badge/Docker-Compose-2496ED?logo=docker&logoColor=white">
  <img alt="nginx" src="https://img.shields.io/badge/nginx-TLS-009639?logo=nginx&logoColor=white">
</p>
<p align="center">
  <img alt="xUnit" src="https://img.shields.io/badge/tests-xUnit-5E1F87">
  <img alt="Vitest" src="https://img.shields.io/badge/tests-Vitest-6E9F18?logo=vitest&logoColor=white">
  <img alt="Canon TM-300 plotter" src="https://img.shields.io/badge/plotter-Canon_TM--300_914_mm-C00000">
  <img alt="Konica Minolta bizhub C654 MFP" src="https://img.shields.io/badge/MFP-bizhub_C654-0060A9">
  <a href="LICENSE"><img alt="MIT license" src="https://img.shields.io/badge/license-MIT-2EA44F"></a>
</p>

<p align="center">
  <a href="#features">Features</a> ·
  <a href="#layout-rules">Layout rules</a> ·
  <a href="#how-it-works">How it works</a> ·
  <a href="#running-on-a-server">Running</a> ·
  <a href="#configuration">Configuration</a> ·
  <a href="#development">Development</a> ·
  <a href="#operational-notes">Operations</a>
</p>

---

An employee uploads a PDF and sets the number of copies. The service detects the format of every sheet,
decides which device prints it, lays the sheets out on the roll to use less paper, and sends them to print.

The user interface is in Russian and English: switch with RU / EN in the header or on the sign-in page.

| What | Where | How |
|---|---|---|
| A4 and A3 | Konica Minolta bizhub C654 office MFP | A4 optionally hole-punched |
| Everything else | Canon TM-300 plotter, 914 mm roll | 1:1 scale, through the Canon driver on the plotter PC, colour or B&W as chosen |

## Features

- PDF upload: a multi-page file is split into sheets, the format is detected from the page size.
- "Из загруженных" (from uploaded): reprint your own files that were sent before (an administrator sees
  everyone's). A file that was uploaded but not sent to print is deleted from the server when you leave the
  "Новое задание" (new job) page, close the tab or remove it from the draft.
- Scans are supported: a sheet may differ from its format by up to 50 mm per side, and be up to 100 mm larger
  (scanner white margins: A0 arrives as 913×1200 mm). A4 and A3 - up to 15 mm. A scan wider than the printable width
  but not wider than the roll prints 1:1 centred: only the edges of the white margins are not printed.
- Non-standard sheets (a size like no format, or wider than the roll) are accepted too, e.g. «913×1200 mm»;
  before printing you choose a print size for them, and the drawing fits into it.
- Roll layout with a preview and a paper-usage estimate before anything is printed.
- Manual print size: by default a sheet prints at its own size, but any sheet (or a whole set at once)
  can be printed at another format or a custom size. The drawing is fitted in whole, keeping its
  proportions, and the scale is shown next to it. For example, shrink an A1 to A3 for the MFP, or print
  a slightly-off scan at exactly A1. A4 and A3 go to the MFP; everything else, and custom sizes, to the plotter.
- Colour for the whole job: «As in the drawing» (default, colours print as in the file) or «Black and white»
  (everything in greys, on both the plotter and the MFP).
- In-app drawing viewer: actual size, nearest format and the deviation from it. It also works for sheets
  the service rejected, to see what is wrong with them.
- My jobs: status, print progress, cancel, retry after a failure.
- Shared queue: who is ahead of you on the plotter and on the printer. Read-only.
- Administration: print-room queue, all orders, users.
- Dark and light themes.
- Interface language: Russian or English, with the RU / EN switch in the header and on the sign-in page.
  Error messages from the services come in the chosen language. Job titles, names and print job
  descriptions already stored are not translated.

## Layout rules

The full format table is in [`format.xlsx`](format.xlsx); in the app, see the «Print rules» button.

1. A4 and A3 go to the office printer, all other formats to the plotter.
2. Plotter paper is consumed along the roll length. If the long side of a sheet fits across the roll
   (A4x3, A4x4, A3x3, A2, A1), the sheet is rotated.
3. Several copies of one drawing are printed in pairs on one sheet. Two A2 make one A1 sheet. Exception: A4x3.
4. Different drawings with the same short side (A4x4-A4x9, A2, A3x4-A3x7) are placed side by side if that
   saves paper. The shorter one is centred along the length.
5. The scale is always 1:1. Roll space is allotted by the real sheet size, not the nominal format size,
   so scans are printed in full.
6. A format wider than the printable width of the roll (A0x2) is rejected at upload.

The layout logic lives in `src/Shared/Format.Layout`: `FormatCatalog` (formats and tolerances),
`FormatValidator` (what can be printed), `LayoutPlanner` (the layout itself).

## How it works

```
browser ──HTTPS──> web (nginx + Angular)
                    ├─ /api/auth      ─> auth     ─┐
                    ├─ /api/drawings  ─> storage  ─┼─> postgres
                    └─ /api/print     ─> print    ─┘
                                          │   └──> storage (drawing files)
                       storage ──> seaweedfs (S3)
                       print   ──> cups ──> MFP (and the plotter in HP-GL/2 fallback mode)
                       print   <── plotter PC service ──> Canon driver ──> plotter
```

| Service | What it does |
|---|---|
| `auth` | Sign-in, JWT (RSA-signed), session refresh via cookie, users |
| `storage` | PDF intake, splitting into sheets, format detection, drawing library |
| `print` | Layout preview, orders, queue, building roll sheets, sending to CUPS and to the plotter PC service, job tracking |
| `web` | Angular app and TLS reverse proxy |
| `cups` | Print server with the `plotter` and `office` queues |
| plotter PC service | Windows service on the PC with the Canon TM-300 driver: takes plotter sheets and prints them through the driver |
| `postgres` | Three databases: `format_auth`, `format_storage`, `format_print` |
| `seaweedfs` | Drawing file storage (S3) |

Stack: .NET 10 (minimal API, EF Core, Npgsql, PDFsharp), Angular 22, Taiga UI 5, Tailwind CSS 4, pdf.js, PostgreSQL 17,
SeaweedFS, CUPS. Plotter PC service: .NET 10, Windows service, PDFium, System.Printing.

### Repository layout

```
src/Services/Auth|Storage|Print   services
src/Agents/Format.PlotterAgent    Windows service for the plotter PC: prints sheets through the Canon driver
src/Shared/Format.Layout          formats and layout, shared by storage and print
src/Shared/Format.Security        JWT validation
src/Shared/Format.ServiceDefaults secrets from files, migrations at startup
frontend/                         Angular app and nginx configuration
deploy/                           docker-compose, CUPS image, secret and certificate scripts
tests/                            layout, print and storage tests
```

## Running on a server

You need Docker with Compose and network access from the server to the printers. Run all commands from
the repository root.

**1. Secrets.** Passwords, keys and the first administrator. Created once; running the script again
overwrites nothing. The e-mail must be in the allowed domain (see `Users__AllowedEmailDomain`).

```sh
docker run --rm -v "$PWD/deploy/secrets:/secrets" --entrypoint sh alpine/openssl /secrets/make-secrets.sh admin@ite.spb.ru
```

The script prints the first administrator's e-mail and password. Change the password in the profile after
the first sign-in. Run it with `docker run --rm -it` and without the e-mail at the end, and the script asks for it.
On a server that is already running the script can be run again: it only creates missing files, such as the
plotter service key `PlotterAgent__Key`, and leaves the existing ones alone.

**2. Certificate** for the address the service will be opened at:

```sh
docker run --rm -v "$PWD/deploy/certs:/certs" --entrypoint sh alpine/openssl /certs/make-certs.sh print.ite.spb.ru
```

This creates a private certificate authority, `deploy/certs/ca.crt`. Add it to the trusted roots on the
workstations so browsers do not complain.

**3. Start:**

```sh
docker compose -f deploy/docker-compose.yml up -d --build
```

Databases, tables and the drawing bucket are created automatically. The service opens at
`https://<server address>`.

**4. Plotter PC.** Plotter sheets are printed by a Windows service on the PC with the Canon TM-300 driver:
this way colours come out as rich as when printing from Windows. While the PC is off, sheets wait in the
queue and print once it is back. Requires the .NET 10 SDK. On the PC, in PowerShell as administrator, from
the repository root:

```powershell
.\deploy\plotter-agent\install.ps1 -ServerUrl https://print.ite.spb.ru/ `
    -CertificatePath .\server.crt -KeyPath .\PlotterAgent__Key
```

`server.crt` and `PlotterAgent__Key` are copies of `deploy/certs/server.crt` and
`deploy/secrets/PlotterAgent__Key` from the server. They can be deleted after installation: the service keeps
the key and the certificate fingerprint itself (`C:\Program Files\Format\PlotterAgent`). Running the script
again updates the service; `install.ps1 -Uninstall` removes it. The service log is in Event Viewer →
Application, source `Format.PlotterAgent`.

**Checking the state:**

```sh
docker compose -f deploy/docker-compose.yml ps -a
docker compose -f deploy/docker-compose.yml logs print cups --tail 100
```

The plotter PC service log is on the PC itself, see «If the plotter does not print».

`seaweedfs-init` in `Exited (0)` state is normal: it creates the bucket and exits.

**Updating** after `git pull` is the same start command. Data lives in the `format_pgdata`,
`format_seaweed` and `format_spool` volumes and survives rebuilds. If the update adds new secrets, run
`make-secrets.sh` again first (step 1): compose will not start without the secret file. If the plotter PC
service changed, run `git pull` on the PC and run `install.ps1` again without parameters.

### If the plotter does not print

The site shows the plotter as «offline» and sheets wait: the server hears nothing from the PC service.
On the plotter PC, in PowerShell:

```powershell
Get-Service FormatPlotterAgent                       # should be Running
Start-Service FormatPlotterAgent                     # if it is stopped
Get-WinEvent -LogName Application -MaxEvents 30 |
    Where-Object ProviderName -eq Format.PlotterAgent | Format-List TimeCreated, Message
```

What the log may say:

| Message | What to do |
|---|---|
| The server did not accept the service key | The key on the PC differs from `deploy/secrets/PlotterAgent__Key` on the server. Run `install.ps1 -KeyPath <copy of the key>` |
| SSL / certificate error | The site certificate was reissued. Run `install.ps1 -CertificatePath <new server.crt>` |
| Printer «Canon TM-300» not found | The printer has another name in Windows. Look it up with `Get-Printer` and run `install.ps1 -PrinterName "<name>"` |
| Could not reach the server | The PC cannot see the site: check the network and the address in `C:\Program Files\Format\PlotterAgent\appsettings.json` |
| A job sits in «Spooling» for hours in the Windows queue on the plotter PC | The Canon driver did this with heavy drawings while the service sent them as vectors. Check that `RasterDpi` in the service's `appsettings.json` is not 0 and `VectorObjectLimit` is not too large. Restarting the «Print Spooler» service clears the stuck job |
| The plotter does not answer SNMP | The service cannot tell when the last sheet has finished and counts it as printed after a minute. Check: `& "C:\Program Files\Format\PlotterAgent\Format.PlotterAgent.exe" plotter-status 192.168.0.3`. If it does not answer, enable SNMP on the plotter (community `public`, read-only) |

If the service is online but a sheet does not move, its state shows on the site in the order: «out of
paper», «cover open» and so on come from the Canon driver. The Windows queue is in «Printers & scanners» →
«Canon TM-300» → «Open queue».

### Trying it without real printers

Virtual PDF printers stand in for the plotter and the MFP; the «printed» output goes to
`deploy/cups-dev/out`. In this mode the plotter prints through CUPS, no plotter PC service needed:

```sh
docker compose -f deploy/docker-compose.yml -f deploy/docker-compose.local.yml up -d --build
```

## Configuration

Everything is configured in `deploy/docker-compose.yml`.

### Plotter and layout

| Setting | Value | Meaning |
|---|---|---|
| `Plotter__RollWidth` | 914 | Roll width, mm |
| `Plotter__SideMargin` | 3 | Unprintable margin at each roll edge, mm |
| `Plotter__Gap` | 10 | Gap between two drawings on one sheet, mm |
| `Plotter__LeadMargin` | 10 | Space before a drawing along the length, mm |
| `Plotter__TrailMargin` | 0 | Space after a drawing along the length, mm |
| `Plotter__FormatTolerance` | 50 | Allowed deviation of a sheet from its format, mm |
| `Plotter__OfficeFormatTolerance` | 15 | Same for A4 and A3, mm |
| `Plotter__PairOnlyIfSaves` | false | Pair duplicate copies only when that saves roll length |

These settings must match between `storage` and `print`; in compose they are defined once in a shared block.

### Printers

| Setting | Meaning |
|---|---|
| `PLOTTER_URI`, `OFFICE_URI` | Network addresses of the plotter and the MFP |
| `PLOTTER_MODEL`, `OFFICE_MODEL` | `everywhere` (driverless) or a PPD path inside the CUPS image. Plotter: `format-plotter.ppd` (HP-GL/2, 600 dpi) |
| `OFFICE_OPTIONS` | Installed MFP options, such as the finisher and the hole punch |
| `Cups__Plotter__JobOptions__*` | Options for every plotter job: feed, quality, cutting |
| `Cups__Office__JobOptions__*` | Options for every MFP job |
| `Cups__Office__PunchJobOptions__*` | What to add to a job when hole punching is ordered. Empty: punching is not offered in the UI |
| `Cups__*__MonochromeJobOptions__*` | What to add to a job for black-and-white printing, besides the standard `print-color-mode=monochrome`. MFP: `SelectColor=Grayscale` |
| `PlotterAgent__Enabled` | `true` - plotter sheets are printed by the plotter PC service, `false` - by CUPS over HP-GL/2 |
| `PlotterAgent__DisplayName` | Plotter name shown in the interface when printing through the PC |

### Other

| Setting | Meaning |
|---|---|
| `Users__AllowedEmailDomain` | E-mail domain users can be registered with |
| `Pickup__Location`, `Pickup__Hours` | Where and when to pick up prints, shown to users |
| `Jwt__AccessTokenMinutes` | Access token lifetime |

## Development

You need the .NET 10 SDK, Node.js 22 and Docker.

**1. Environment:** PostgreSQL, SeaweedFS and CUPS with virtual printers:

```sh
docker compose -f deploy/docker-compose.dev.yml up -d
```

**2. Services**, each in its own terminal. Development settings are in `appsettings.Development.json`,
migrations are applied at startup, and the JWT signing key is generated automatically.

```sh
dotnet run --project src/Services/Auth/Format.Auth.Api        # http://localhost:5169
dotnet run --project src/Services/Storage/Format.Storage.Api  # http://localhost:5133
dotnet run --project src/Services/Print/Format.Print.Api      # http://localhost:5134
```

**3. Frontend:**

```sh
cd frontend
npm install
npm start    # http://localhost:4200, /api requests are proxied to the services
```

The development administrator is set in the `auth` service's `appsettings.Development.json`.

### Tests

```sh
dotnet test Format.slnx          # layout, printing, storage
cd frontend && npm test          # frontend
```

`CupsIntegrationTests` checks sending to CUPS only when CUPS is reachable at `localhost:631`
(the environment from step 1). Without it the test silently passes.

### Database migrations

```sh
dotnet tool restore
dotnet ef migrations add <Name> --project src/Services/Print/Format.Print.Api
```

For other services use their project path. No need to apply them by hand: the service does it at startup.

## Operational notes

- **The plotter prints through the Canon driver on the plotter PC** (`src/Agents/Format.PlotterAgent`). The
  service builds the roll sheet as a PDF and keeps it in the spool until the PC service takes it. The PC
  service draws the PDF into the driver with PDFium and reports back what happened to
  the sheet. Details:
  - the sheet is always as wide as the whole roll, 914 mm, as long as needs unwinding, with the drawing
    centred. Checked on the plotter: a sheet narrower than the roll gets turned by the plotter itself, long
    side along the roll, wasting paper. The service switches off the driver's 90° rotation and «save paper»
    and sets the roll width to 36 inches (`RollWidth` in the service's `appsettings.json`);
  - an ordinary sheet goes to the driver as vectors, a heavy one as a 300 dpi picture (`RasterDpi`). Heavy
    means more than 1000 objects on the page (`VectorObjectLimit`): an AutoCAD drawing with SHX text is tens
    of thousands of lines. As vectors the Canon driver spent minutes on such a sheet and then left an empty
    «Spooling» job in the Windows queue that held up the whole queue. `RasterDpi: 0` means always vectors.
    Object count of a file: `Format.PlotterAgent.exe pdf-objects file.pdf`;
  - up to 10 sheets sit in the Windows queue at once (`MaxInFlight`), so the plotter prints them back to
    back without cleaning the head in between. The service tracks each sheet by its Windows job number:
    while it is there, the site shows its state («waiting for its turn»), and cancelling removes it from the
    Windows queue;
  - the queue on the site matches the real one. The plotter takes one job at a time from Windows, so a sheet
    counts as printed when the plotter takes the next one, and the last one when the plotter reports over
    SNMP (read-only) that it is idle and stays so for 10 seconds. If
    the display shows something other than «Ready to print.» or «Sleeping.» (out of paper, say), that text
    appears on the site in the order. Plotter address and ready texts: `PlotterAddress` and `ReadyDisplay`
    in the service's `appsettings.json`;
  - the admin queue shows whose sheet is printing now and whose are waiting, with author and department,
    plus a cancel button. A sheet the plotter is already printing can only be stopped with the button on the
    plotter; the order's next sheets will not go out;
  - while the PC is off, the plotter shows as «offline» in the interface and sheets wait. If the service took
    a sheet and has been silent for more than 2 hours, the sheet is marked as failed and the order can be retried;
  - cancelling an order stops a sheet while it is still in the Windows queue.
- **Fallback mode: HP-GL/2 through CUPS** (`PlotterAgent__Enabled: "false"`). Colours are paler than through
  the driver: that is how the plotter handles HP-GL/2.
- **In CUPS mode the plotter prints in HP-GL/2 at 600 dpi.** Over IPP it only accepts 300 dpi raster, and fine
  drawing dashes get lost. So the `plotter` queue sends data to port 9100: the `deploy/cups/hpgl` filter
  rasterises the PDF with Ghostscript at 600 dpi and packs it into HP RTL. A sheet prints 1:1 at the PDF
  page size, and the sheet size is passed to the plotter, so it does not feed extra paper. Details:
  - colour is chosen per sheet: a sheet with anything coloured on it prints in colour, the rest in black
    and white (1 bit, greys dithered). A colour sheet is sent with a palette - one colour index per
    pixel - when it has no more than 255 colours (a typical CAD drawing). The plotter decodes full RGB
    slower than it prints, and on large colour sheets the carriage kept stopping; a palette is several
    times less data. A sheet with more colours (a photo, a colour scan) is sent as full RGB. When the job
    is set to black and white, a colour sheet is sent with a palette of 256 greys, and the plotter does
    the dithering itself: dithering colour to black dots on the server breaks thin coloured lines into dots;
  - a 3 mm unprintable margin is cropped at each roll edge (`*FmtSideMargin` in
    `deploy/cups/hpgl/format-plotter.ppd`): the plotter starts the raster at the edge of the printable area;
  - feed, quality and cutting come from the plotter's panel settings. HP-GL/2 print quality on the panel
    should be set to «Быстрое» (Fast): in high quality the carriage moves several times slower, while
    dashes and small text are just as visible in Fast. A job cannot change the quality: the plotter
    ignores the `QL` command. After a settings reset or a plotter replacement, set it again;
  - «printed» in the service means «the plotter accepted the job».

  Canon's own Linux driver prints at 600 dpi, but only at standard sizes and always fitted to the page,
  so it does not suit 1:1 printing.
- **The plotter fallback mode is IPP at 300 dpi** (`PLOTTER_MODEL: everywhere`, an `ipp://` address; see the
  comment in `deploy/docker-compose.yml`). In this mode standard sizes are removed from the queue
  description - otherwise CUPS substitutes a similar size (a 914×604 mm sheet becomes ARCH D) and prints it
  rotated and off-scale - and thin lines are thickened by one pixel by the `deploy/cups/thicken` filter so
  dashes show up; text and thick lines get 0.085 mm bolder. Details are in `deploy/cups/entrypoint.sh`.
- **Printer unavailable at startup.** CUPS retries creating the queue every 30 seconds; until then the
  printer shows as unavailable in the UI.
- **An order in the «error» state** can be retried: sheets already printed are not sent again.
  Files of failed orders are kept for 7 days.
- **A4 and A3 larger than their format** print 1:1, and whatever is outside the sheet is not printed. The
  service warns about this in the job list and in the viewer.
- **Secrets and certificates** (`deploy/secrets`, `deploy/certs`) are not committed. When moving to another
  server, move them together with the volumes, otherwise the database will not open with the old password.

## License

[MIT](LICENSE), © 2026 13cyberpunk02.

The license does not cover the Konica Minolta driver files: `deploy/cups/ppd/KMbeuC754ux.ppd` and
`deploy/cups/filters`. The rights to them belong to their authors.
