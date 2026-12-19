# SIMRS Gramedika

A cross-platform reimplementation of [SIMRS Khanza](https://github.com/mas-elkhanza/SIMRS-Khanza), the open-source Indonesian
hospital information system, written in C# on .NET 10 with Avalonia UI.

It connects to the existing Khanza MySQL/MariaDB database (`sik`) and uses Khanza accounts and access rights.

> **Alpha software.** Many screens are read-only, most legacy actions have not been audited yet, and transactions have only been
> tested against synthetic databases. See [Before using real data](#before-using-real-data).

- [How big is this project](#how-big-is-this-project)
- [Progress](#progress)
- [What you can do today](#what-you-can-do-today)
- [Technical details](#technical-details)
- [Build, test, install](#build-test-install)

## How big is this project

SIMRS Khanza is a very large application: registration, outpatient, inpatient and emergency care, medical records, pharmacy,
laboratory, radiology, billing, accounting, HR, inventory, assets, kitchen, blood bank, library, parking, analytics and dozens of
integrations with national health services. Rebuilding it is a long-running effort.

### The system being rewritten

Measured on the upstream source snapshot `6da4e15` (2 November 2026) used as the reference:

| Legacy SIMRS Khanza (Java) | Size |
|---|---:|
| Java source files | 1,678 |
| Lines in those files (including generated Swing UI code) | about 2.2 million |
| NetBeans form definitions (`.form`) | 1,492 |
| Jasper report templates (`.jrxml`) | 1,326 |
| Folders of companion web apps (`webapps/`) | 62 |
| `CREATE TABLE` statements in the [schema dump](docs/audit/schema_sik.sql) | 1,199 |
| Dashboard tiles in menus A–U | 1,224 |
| Tracked features (windows, actions, popup entries, tiles) | 15,843 |

### The rewrite so far

Measured from tracked source files at commit `a21f141` (17 December 2026). Line counts include blank lines and comments.

| Project | C# files | C# lines | Contents |
|---|---:|---:|---|
| `SimrsGramedika.UI` | 178 | 32,983 | Avalonia desktop app, plus 40 AXAML files (4,328 lines) |
| `SimrsGramedika.Data` | 225 | 43,433 | Repositories, services, screen specifications, journals |
| `SimrsGramedika.Tests` | 100 | 13,239 | xUnit tests, headless UI tests, database fixtures |
| `SimrsGramedika.Core` | 13 | 1,992 | Entities, authentication, legacy permission map (partly generated) |
| `SimrsGramedika.Config` | 3 | 368 | Per-user connection profiles |
| **Total** | **519** | **92,015** | 96,343 lines including AXAML |

First commit: 3 November 2026. The line counts of the two code bases are not a progress measure: many screens here are generated from
short specifications, and covering a screen is far less than matching its behaviour.

The current source version is `0.6.5-alpha.202612191456`; see [Download](#download) for the published installer.

## Progress

The measures below describe different kinds of coverage. None alone measures readiness for hospital use.

### 1. Screen coverage: 1,041 of 1,224 dashboard tiles (85%)

A tile counts when it opens a screen. It does **not** mean the screen does everything the Java version does. Shared tiles are counted in
each category where they appear.

| Menu | Area | Tiles with a screen | Scope of these screens |
|---|---|---:|---|
| A | Registration, outpatient/inpatient services, billing | 34/34 | Main care workflows, see below ([notes](docs/audit/MENU_A_STATUS.md)) |
| B | Barcode-based procedures and drugs, environmental health lab | 16/16 | |
| C | Attendance, staff, occupational safety, infection-control audits, patient safety | 61/61 | |
| D | Pharmacy inventory, patient stock, prescription review, reports | 75/75 | Some stock transactions; several screens are lists or reports |
| E | Non-medical logistics | 33/33 | Masters, reports, stocktake, outgoing stock, purchasing, receiving, returns, donations, orders, requests and proposals |
| F | Kitchen inventory and purchasing | 27/27 | Kitchen masters, reports and the same stock transactions and documents as menu E |
| G | Assets, CSSD, maintenance, environmental health | 28/28 | Editable masters and logs; asset transactions are entered in Khanza |
| H | Parking | 3/3 | Tariffs, cards, check-in; no checkout or fees |
| I | Billing, deposits, receivables, drug and procedure reports | 60/60 | Read-only reports; fee summaries cover procedures only ([notes](docs/audit/MENU_BELUM_DAN_PELAJARAN_I.md)) |
| J | ICD masters, visit, diagnosis and operational reports | 96/96 | ([notes](docs/audit/MENU_J_STATUS.md)) |
| K | Tariffs, finance masters, payables, receivables, journals | 87/87 | Tariffs and accounts, manual journal, payables, receivables and doctor fee payment; some ledgers read-only ([notes](docs/audit/MENU_K_STATUS.md)) |
| L | Bridging (BPJS VClaim, Aplicare, PCare, INA-CBG, Ministry of Health, third parties) | 0/183 | Deferred: needs credentials and external test environments |
| M | Patient records | 255/255 | Clinical forms and reports; many other records remain read-only ([audit](docs/tracker/AUDIT_REKAM_MEDIS.md)) |
| N | Blood transfusion unit | 11/11 | Editable references; donations and stock read-only ([notes](docs/audit/MENU_NR_STATUS.md)) |
| O | Analytics and infographics | 113/113 | Aggregate tables; charts not drawn yet ([notes](docs/audit/MENU_O_STATUS.md)) |
| P | Letters, consent forms, patient announcements | 45/45 | Editable registers, patient letters, consent and statement forms; signatures can be queued for the Khanza web app, photos are taken there ([notes](docs/audit/MENU_P_STATUS.md)) |
| Q | Library and digital collection | 16/16 | Editable catalogue; loans read-only ([notes](docs/audit/MENU_Q_STATUS.md)) |
| R | Construction and infection-control risk assessment | 10/10 | Editable references; project lists read-only ([notes](docs/audit/MENU_NR_STATUS.md)) |
| S | Store, minimarket, cooperative | 25/25 | Masters, sales, credit, returns, purchasing, receiving, orders and stocktake; no receipt printing or unit conversion ([notes](docs/audit/MENU_S_STATUS.md)) |
| T | Philanthropy, CSR and zakat reference data | 16/16 | Full create, edit and delete |
| U | Settings, tariffs, queue displays, accounts | 30/30 | Plus a database backup tile ([notes](docs/audit/MENU_U_STATUS.md)) |

### 2. Feature parity: the long road

The [feature tracker](docs/tracker/README.md) inventories the Java source and records evidence for every item that has been assessed.
Status on 19 December 2026:

| Item type | Total | Complete | Partial | Missing | Deferred | Not yet audited |
|---|---:|---:|---:|---:|---:|---:|
| Actions (buttons and controls) | 10,673 | 13 | 838 | 163 | 1 | 9,658 |
| Popup menu entries | 2,652 | 0 | 232 | 192 | 0 | 2,228 |
| Windows | 1,294 | 0 | 70 | 0 | 0 | 1,224 |

That is **1,509 of 14,619 non-tile items assessed (about 10.3%)**, and 13 marked complete. "Complete" requires evidence for the whole
flow, so working features often stay "partial". Current numbers are in the [generated summary](docs/tracker/RINGKASAN.md); the
[chart view](docs/tracker/GRAFIK.html) can be opened locally in a browser.

### 3. Static mapping of database writes

The [function map](docs/tracker/PETA_FUNGSI.md) matches Java windows and write operations to code in this project.
It identifies **1,885 of 2,202 table-and-write-operation pairs (86%)**, and all mapped writes for **579 of 743**
Java windows that write data (683, or 92%, have at least a partial mapping). The map was regenerated on 19 December 2026. The per-tile view (all 1,224 dashboard tiles with their Java window, whether Java writes data, and the Gramedika screen) is in [peta-tile.tsv](docs/tracker/peta-tile.tsv). This is an upper bound, not proven functional equivalence: matching a table and operation
does not establish the same validation, workflow, accounting, permissions, or print output. Bridging, journals and stock history are excluded from this measure.

#### Tiles by write capability, per menu

Only tiles whose Java window writes data are counted. "Generic form" means an editable master or form screen; "custom screen" means a purpose-built screen (see its audit for write coverage); "display only" means Java writes data but Gramedika only shows it; "deferred" is Menu L; "?" means the Java window could not be traced from `frmUtama`. The per-tile list is [peta-tile.tsv](docs/tracker/peta-tile.tsv).

| Menu | Tiles | Java writes data | Generic form | Custom screen | Display only | Deferred | ? |
|---|---:|---:|---:|---:|---:|---:|---:|
| A | 34 | 32 | 8 | 23 | 1 | 0 | 1 |
| B | 16 | 14 | 0 | 14 | 0 | 0 | 0 |
| C | 61 | 41 | 39 | 2 | 0 | 0 | 2 |
| D | 75 | 33 | 11 | 12 | 10 | 0 | 0 |
| E | 33 | 15 | 5 | 9 | 1 | 0 | 0 |
| F | 27 | 13 | 4 | 9 | 0 | 0 | 0 |
| G | 28 | 27 | 16 | 0 | 11 | 0 | 0 |
| H | 3 | 2 | 1 | 1 | 0 | 0 | 0 |
| I | 60 | 2 | 1 | 0 | 1 | 0 | 1 |
| J | 96 | 6 | 4 | 0 | 2 | 0 | 0 |
| K | 87 | 54 | 24 | 13 | 17 | 0 | 0 |
| L | 183 | 97 | 0 | 0 | 0 | 97 | 3 |
| M | 255 | 242 | 227 | 8 | 7 | 0 | 1 |
| N | 11 | 11 | 2 | 0 | 9 | 0 | 0 |
| O | 113 | 0 | 0 | 0 | 0 | 0 | 0 |
| P | 45 | 43 | 42 | 1 | 0 | 0 | 0 |
| Q | 16 | 12 | 10 | 0 | 2 | 0 | 0 |
| R | 10 | 10 | 9 | 0 | 1 | 0 | 0 |
| S | 25 | 18 | 5 | 11 | 2 | 0 | 0 |
| T | 16 | 16 | 16 | 0 | 0 | 0 | 0 |
| U | 30 | 29 | 21 | 8 | 0 | 0 | 0 |
| **Total** | **1224** | **717** | **445** | **111** | **64** | **97** | **8** |

Menu L is deferred in this application; a separate bridging project exists, but its capabilities have not been mapped
one by one against all 183 Menu L tiles.

## What you can do today

These workflows write to the database. Each follows the Java source for tables, permissions and, where listed, journals, but many
have limits that are described in the audit documents.

| Area | Available |
|---|---|
| Registration ([audit](docs/tracker/AUDIT_REGISTRASI.md)) | Register visits with Khanza queue numbering; new patients with Khanza medical record numbers; patient notes and status; deceased record; internal, incoming and outgoing referrals; sick-leave letter; letterhead printing |
| Emergency | Registration and triage entry |
| Outpatient ([audit](docs/tracker/AUDIT_RAWAT_JALAN.md)) | a tabbed visit page like the Java one; SOAPIE notes; doctor notes; doctor and staff procedures with journals; ICD-10/ICD-9 entry; send, edit and cancel prescriptions including compounded ones, lab and radiology requests; write and print the medical resume |
| Dashboard ([audit](docs/tracker/AUDIT_PERJALANAN_PASIEN.md)) | Read-only patient journey view for today's outpatients and current inpatients, with indicators for clinical notes, orders, prescriptions and payment |
| Inpatient ([audit](docs/tracker/AUDIT_RAWAT_INAP.md)) | Admission; SOAPIE; procedures with journals, including correction and deletion; obstetric and gynaecology exams; removal of wrongly entered room stays; mother and baby rooming-in with a combined bill; surgery charges with theatre drugs and operative reports; discharge summary and room release; discharge prescriptions from request to validation, handover, and full or partial return |
| Medical records ([audit](docs/tracker/AUDIT_REKAM_MEDIS.md)) | Fill, edit, delete and print clinical forms, including Bromage, Steward and Aldrette recovery scores, specialty assessments, screenings, observation sheets, anesthesia readiness checklists, hemodialysis records, nutrition care, ADIME nutrition notes, geriatric, poisoning, infectious disease and low-immunity assessments, initial physiotherapy, fibrinolytic checklist, and suicide, elopement and violence risk assessments; pre-anesthesia assessment, anesthesia-sedation record, sign-in, time-out and sign-out surgical checklists, post-operative checklist, delivery record, ESWL documentation and the rehabilitation medical assessment. Nutrition care follows Java for daily entries and BMI calculation. Hemodialysis entries follow Java for timestamped sessions and doctor ownership. The audit records each form's limits; manual and hospital-database validation remain open |
| Pharmacy | Validate outpatient and inpatient prescriptions including compounded ones, add or substitute drugs, cancel a validation, record outpatient handover; direct sales to registered patients, including batch and non-batch stock at one location; purchase drugs and supplies, return to supplier, and accept limited customer returns for paid over-the-counter sales. Stock transfer, stocktake, outgoing stock and requests are also available. Sales and returns have limits for VAT, compounded items, discounts and extra charges |
| Laboratory and radiology | Record results; post journals on save and reverse them on delete |
| Cashier ([audit](docs/tracker/AUDIT_PELAYANAN_INTI.md)) | Combined outpatient and inpatient billing and receipt reprint, for one payment account without admin fee; save a bill as a patient receivable with a down payment, record and cancel installments, discounts and write-offs; inpatient deposits, additional and reduced charges, direct medicine charges, and medicine returns/cancellation before billing in both visit types. Outpatient return is an extension because Khanza has no matching cashier action; reconcile its accounts before use. Returns after billing and rooming-in baby returns still need Khanza |
| Finance | Manual balanced journal, tariffs and accounts; invoice consignment, validation and payment of supplier debts; other debts, service receivables and doctor fee payment |
| Logistics (non-medical and kitchen) | Stocktake, outgoing stock, purchasing, receiving, returns to supplier, donations, orders, requests and proposals |
| Store and cooperative | Sales, credit sales and installments, sales returns, purchasing, orders, receiving, returns to supplier and stocktake; transactions can be cancelled with stock and journal reversal |

Generic report screens can be exported to CSV or printed as a letterhead PDF. A connection profile setting mirrors Khanza's
`TANGGALMUNDUR`: when backdating is off, only the main administrator can choose the date and time on clinical entries.
As in Khanza, a visit is locked for billing purposes only once it has billing rows.

Right-clicking a patient row in the main patient lists opens a context menu filtered by Khanza permissions.

Referral letters, sick-leave letters and the outpatient resume carry a QR code identifying the signing doctor, as Khanza does. It is
**not** a certified electronic signature.

### Next priorities

1. Run the transactions on a safe copy of a real hospital database and compare journals and stock with Khanza Java.
2. Test concurrent use alongside Java clients.
3. Close remaining core workflow gaps: outpatient deposits, partial billing, returns after billing and rooming-in baby returns.
4. Click through the newer screens, test the server setup wizard end to end, and close print/report parity ([session 136](docs/handover/136-SESSION-2026-12-17.md)).
5. Bridging (menu L), once specifications and test credentials are available.

The working list is in [PRIORITAS.md](docs/tracker/PRIORITAS.md) (Indonesian).

## Technical details

| Layer | Technology |
|---|---|
| Language and runtime | C#, .NET 10 |
| Desktop UI | Avalonia 12 (Fluent theme, DataGrid, Inter font), light and dark themes |
| Database | MySQL / MariaDB through MySqlConnector; Pomelo Entity Framework Core for earlier clinical screens, direct SQL for most newer features |
| Printing | QuestPDF, QRCoder |
| Tests | xUnit, Avalonia.Headless with Skia |
| Packaging | Inno Setup, Debian and RPM packages, macOS DMG ([installer notes](installer/README.md)) |
| Tracker tooling | Node.js 22 |

### Architecture

- **One window, many pages.** The A–U dashboard is built from a catalogue of the 1,224 legacy tiles and filtered by each account's
  Khanza access rights.
- **Specification-driven screens.** `MasterSpec` (search, add, edit, delete, CSV) and `ReportSpec` (search, period filter, totals, CSV)
  describe most menu screens; two generic views render them. Complex workflows have dedicated views and services.
- **Existing schema first.** The app works on the Khanza tables so that data stays readable by Khanza. Features that need extra tables
  ship SQL scripts: [discharge prescription handover](docs/migrations/20261125_serah_resep_pulang.sql) and
  [home ownership reference (menu T)](docs/audit/menu_t_kepemilikan_rumah.sql).
- **Transaction safety.** The transactional care and billing workflows lock the visit row (`reg_periksa ... FOR UPDATE`), re-check
  billing status and current data, then commit documents, stock movements and double-entry journals together or not at all.

More in [architecture](docs/handover/02-ARCHITECTURE.md) (Indonesian).

### Project layout

```
src/SimrsGramedika.Config   connection profiles
src/SimrsGramedika.Core     domain types, legacy access-right mapping
src/SimrsGramedika.Data     repositories and services on the legacy sik schema
src/SimrsGramedika.UI       Avalonia desktop application
src/SimrsGramedika.Tests    unit, headless-UI, fixture and optional database smoke tests
installer/                  Windows, Linux and macOS packaging
tools/                      feature tracker (node tools/tracker.mjs)
docs/handover               developer handover, runbook, session logs
docs/tracker                feature parity tracker and per-flow audits
docs/audit                  schema, per-menu status and backlog
```

Most internal documents are written in Indonesian.

## Build, test, install

### Requirements

- .NET SDK 10 to build
- An existing SIMRS Khanza database (MySQL 5.7+ or MariaDB 10.4+)
- Windows 10/11 or a Debian/Ubuntu-based Linux desktop (macOS packages are built but ad-hoc signed)

### Build and run

```bash
dotnet build SimrsGramedika.sln
dotnet test SimrsGramedika.sln
dotnet run --project src/SimrsGramedika.UI
```

On first start the app asks whether this computer is a **Client** (enter the database connection: host, port, user, password,
database) or a **Server** (install MariaDB and create a new database with the Khanza structure, an application user and a main
administrator). The server path has not been tested end to end. Profiles are stored per user
(`%APPDATA%\SimrsGramedika` on Windows, `~/.config/SimrsGramedika` on Linux), never in the repository. Settings in the former
`SimrsKhanza` folder are read automatically; saving writes to the new folder and keeps the old file.

### Tests

Latest full fixture suite (19 December 2026):

- Synthetic MariaDB: **135 fixture tests, 121 full-schema tests and 10 server-setup tests passed**.
- Without a database: **327 passed, 119 skipped**.

Passing tests do not cover every form or branch; screens were not clicked through and printed output was not reviewed.

On Windows, `tools\uji-fixture.ps1` starts a temporary MariaDB and runs those suites and then the whole test project.
Fixture tests are enabled with `SIMRS_<NAME>_FIXTURE_PORT` and expect empty local databases named `simrs_<name>_fixture`; see the
[runbook](docs/handover/01-RUNBOOK.md). Optional smoke tests run list and report queries, read-only, against the configured database:

```bash
SIMRS_DB_SMOKE=1 dotnet test SimrsGramedika.sln
```

GitHub Actions checks that the tracker reports are up to date on each push. Packages are built on demand or on a version tag; the
.NET tests are run locally.

### Download

Version `0.6.5-alpha.202612191456` is built by the [Build installers](https://github.com/illustricious/SIMRS-Gramedika/actions/workflows/release.yml)
workflow. Open the latest run and take the packages under *Artifacts* (a GitHub sign-in is needed, and artifacts expire):

| Platform | x64 / amd64 | arm64 |
|---|---|---|
| Windows (Setup EXE; needs the .NET 10 Runtime) | yes | yes |
| Linux .deb and .rpm | yes | yes |
| macOS .dmg (ad-hoc signed, not notarized) | Intel | Apple Silicon |

Published releases are on the [Releases page](https://github.com/illustricious/SIMRS-Gramedika/releases) and are older:
[0.6.0 alpha](https://github.com/illustricious/SIMRS-Gramedika/releases/tag/v0.6.0-alpha.202612102107) (Windows x64 only) and
[0.5.0 alpha](https://github.com/illustricious/SIMRS-Gramedika/releases/tag/v0.5.0-alpha.202612050856) (includes Linux and macOS).
None of the arm64 Windows or Linux packages has been tried on real hardware.

To package it yourself, see [installer/README.md](installer/README.md).

## Before using real data

- Do not develop or experiment against a production database. Use a copy, with the data owner's approval.
- Nothing here has been verified against a real hospital database copy or while Java Khanza clients are writing to it.
- Account mappings and journals need to be reconciled by your finance team.
- The published pre-releases up to `0.3.0-alpha.202611261200` save laboratory and radiology examinations **without journals**.
  Releases up to `0.2.5-alpha` also recorded pharmacy sales in the wrong tables. Data written by those builds needs reconciliation.

## Documentation

- [Developer handover](docs/handover/README.md) and [runbook](docs/handover/01-RUNBOOK.md)
- [Feature tracker](docs/tracker/README.md) and [priorities](docs/tracker/PRIORITAS.md)
- [Core services audit](docs/tracker/AUDIT_PELAYANAN_INTI.md)

## Credits

Based on the data model and business rules of SIMRS Khanza by Windiarto Nugroho and contributors. This project is an independent
reimplementation and is not affiliated with the original authors.
