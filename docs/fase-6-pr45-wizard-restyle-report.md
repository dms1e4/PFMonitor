# Phase 6 Report — Guided Windows wizard restyling (#45)

- **Date:** 22/12/2026
- **Issue:** #45 — graphical and UX restyling of the Windows wizard `PFMonitor.Setup.exe`
- **Branch:** `fase-6/restyling-wizard` (from up-to-date `main`)
- **Status:** design proposal approved by the user, implementation completed including the follow-up UX revision requested after the first visual test, automated checks, single-file publishing and CI completed, sanitized screenshots updated; **manual verification on the real PC/Raspberry Pi completed and confirmed by the user on 22/12/2026 (including `-Verify` OK)**; PR ready for merge/closure (see section 7).

## 1. Goal and approved design proposal

The goal was to make the Windows wizard (`host/PFMonitor.Setup/`, WinForms `net10.0-windows`) more polished and clearly guided for a non-developer end user while keeping every security guarantee and flow from #39, #58, #43 and #44 unchanged.

Before modifying the code, the skills indicated by the issue were evaluated from their official sources (not installed in the repository):

- `desktop-ui-design` (`bateau84/skills`, `SKILL.md`): Windows Fluent conventions, native window chrome, system-modal dialog anti-pattern, OS integration, keyboard/focus requirements. The skills.sh page reported passed security audits (Gen Agent Trust Hub, Socket, Snyk) at evaluation time.
- `UI/UX Design Review` (`rknall/claude-skills`, `SKILL.md`): WCAG 2.1/2.2 contrast/accessibility framework, visual hierarchy, forms and desktop considerations; passed security audits on skills.sh at evaluation time.

The design proposal was approved by the user on 22/12/2026 with these choices:

| Choice | Approved option |
|---|---|
| Palette / visual identity | **A — Blu Fluent/HomeCanvas**: header navy `#17324F`, accent `#0F6CBD`, window background `#F3F6FA`, white surfaces, card border `#D5DEE9`, text `#1B2430`/`#465366`, statuses `#107C41` (OK), `#8A5A00` (warning), `#C42B1C` (error), header pill `#24456A`. |
| Buttons | **Custom rounded buttons** drawn locally with GDI+ (6px radius, 2px focus ring): primary accent filled, secondary white outlined, destructive red outline (filled in the destructive confirmation), link style for collapsible headers. |
| Confirmations | **Coherent app-modal dialog** (`WizardDialog`): title = decision, clear consequences, optional technical details block, **Annulla** as default for both Enter and Esc, verb-named action button, red action button for destructive actions; `-RemoveData` still requires a second separate confirmation. |
| Icon / brand | **Vector monogram** drawn at runtime (monitor with pulse) and app icon generated locally; no external files. |

No new NuGet packages, fonts, images or remote assets were introduced; typography uses system **Segoe UI** and **Consolas**.

## 2. Maintained constraints

- WinForms `net10.0-windows`, `PFMonitor.Setup.exe` self-contained single-file `win-x64`, UAC manifest `requireAdministrator`; no runtime downloads or new dependencies/assets.
- Same scripts and commands reused without duplication or relaxation: `host\install.ps1`, `host\Installer*.ps1`, `host\InstallerVerify.ps1`, `host\uninstall.ps1`, `-Verify`, `-RenewCertificate`, `--rotate-token`, `pnputil`/`Restart-Service`; no CA/OpenSSH flow.
- No PawnIO bundled or installed silently: guided download only after explicit action/consent from the fixed official 2.2.0 URL, mandatory SHA-256/version/Authenticode verification, separate confirmation (default **Annulla**, equivalent to No), temporary file removed on failure/wizard close; **Continua senza PawnIO** and manual selection remain.
- Token shown only once, masked, copied only on explicit action, kept only in memory, never written to logs/files/summaries/screenshots/dialogs; HTTPS-only with pinned certificate, restricted firewall rule, non-administrator service account and PawnIO ACL unchanged; no HVCI/driver blocklist changes.
- All #39/#43/#44 flows and maintenance actions remain available and idempotent.

## 3. Implementation

### New/updated files (`host/PFMonitor.Setup/`)

- `WizardTheme.cs`: approved palette, system fonts, local app icon generation, GDI+ path/contrast helpers, `BadgeKind` and `BannerColors` (Required red, Choice amber, Action blue, Optional grey, Recommended blue; WCAG AA checked).
- `WizardControls.cs`: custom controls — `WizardButton` (rounded, variants, hover/pressed/focus/disabled), `WizardCard`, `StatusBanner` (Info/Success/Warning/Error with icon, optional coloured badge + headline + body), `WizardBadge`, `ChecklistRow`, `WizardStepItem` (clickable checklist item with coloured importance badge, bold/italic styling), `WizardCheckBox` (wrapped text, focus ring), `FieldFrame` (rounded fields with focus/error borders), `CollapsibleSection`, `WizardStepper` (8 steps, full or compact mode), `ServiceStatusPill`, `BrandMark`, `WizardPage` (centered page with custom manual `VScrollBar`, top/bottom padding, wheel hook for descendants and visual tab order — replaces WinForms `AutoScroll`).
- `WizardDialog.cs`: coherent app-modal info/confirmation dialog with safe default (`AcceptButton = CancelButton = cancel`), initial focus on Annulla/Chiudi, scrollable details, accessible names.
- `WizardStrings.cs`: centralized Italian UI strings, including accessible names and dynamic messages, ready for the future English translation (#28); step label/title/subtitle arrays cover the 8 pages.
- `WizardForm.cs`, `WizardForm.Layout.cs`, `WizardForm.Logic.cs`: rewritten shell, page builders, responsive layout methods and unchanged business/security logic.
- `WizardForm` shell: native resizable window (default 1180×820; minimum 760×500 logically, scaled with DPI), header with vector mark, kicker/title/subtitle and local service-status pill, 8-step progress strip, centered cards with action banner (`Cosa devi fare ora - Obbligatorio / Scelta richiesta / Azione richiesta / Opzionale`) and footer with **Indietro** / status / **Avanti** (contextual `Passi HomeCanvas` / `Manutenzione` / `Chiudi`).
- Pages (8):
  1. **Prerequisiti**: intro, action banner, prerequisite checklist card with status icons (package/scripts, published host hash/version, private network, PawnIO device, existing host configuration, optional missing files), refresh button, collapsible sanitized technical log. Security/limits card removed from the wizard: details are prominently documented in the README **Security and limits** section and `docs/install.md` section 12; no white gaps on resize.
  2. **Configurazione**: action banner (`Obbligatorio`) visible immediately at the top on entry; prominent tinted **Reti private rilevate sul PC** card with detected addresses and visual check row (**Rete e porta verificate** / **Configurazione da correggere**); 2-column responsive form card (stacks at narrow widths) with `campo obbligatorio` badge; token card with custom checkbox and hints; **Ricontrolla rete e porta** with footer confirmation.
  3. **PawnIO**: two selectable cards with radio buttons, only the selected card expands its content (install card: explanation, official links, verified data, guided download, path selection, verification, install confirmation; skipped card: `cpu.temp n/d` explanation and, when the device is present, a prominent green **Device PawnIO già rilevato su questo PC** notice); device status card highlighted in green when present.
  4. **Installazione**: structured summary rows without secrets (`Operazione`, `Token`, `PawnIO`, `Verifica automatica`), primary/secondary actions, determinate-space progress bar, status banner, widget data card (Address / masked Token with copy buttons and fit-checked hint), readable verification result box, collapsible sanitized log (closed by default, opened automatically on error); readable at half-screen widths.
  5. **Impronta**: action banner, **Perché serve** card (plain-language reason for TLS pinning, public value, no CA on the Pi), **La tua impronta (SHA-256)** card (monospace field, **Copia impronta**, **Aggiorna**, expiry/external note), **Cosa devi fare (3 passi)** card (copy, open editor with temporary code, paste in Widget panel and save; dynamic Address/editor URL and renewal reminder), **Apri HomeCanvas (http://…:8090)**, collapsible **Pulizia di una vecchia CA sul Raspberry Pi (facoltativa)** (closed by default).
  6. **HomeCanvas**: action banner, widget data card with copy buttons, final verification card with **Esegui verifica (-Verify)**, **Apri HomeCanvas**, outcome; primary button **Passi HomeCanvas**.
  7. **Passi** (new): action banner, clickable **Checklist dei passi HomeCanvas** (7 items with live counter, ticks session-only, colour/bold/italic importance: required red bold, recommended blue bold, optional grey italic; dynamic editor URL/Address), collapsible **Riepilogo senza token** (closed by default) with **Copia riepilogo (senza token)** and **Apri HomeCanvas**; primary button **Manutenzione**.
  8. **Manutenzione**: action banner (`Opzionale`), host/service/tray/fingerprint summary, action buttons (Verify, Rotate token, Renew certificate, Restart PawnIO device/service, Go to fingerprint), token card with status banner, red **Zona pericolosa** card with `-RemoveData` checkbox and **Disinstalla host (uninstall.ps1)...**, collapsible sanitized log with **Dettagli tecnici e log sanificato** readable at narrow widths.
- Accessibility and robustness: screen-reader names on interactive controls and status banners/badges, visible focus rings, visual top-to-bottom/left-to-right tab order assigned on layout, keyboard-safe dialogs (Enter/Esc = Annulla/Chiudi), no `MessageBox` inside the wizard (startup errors in `Program.cs` unchanged), DPI-aware scaling (`OnDpiChanged`, minimum size scaling), vertical scroll only on pages with a custom `VScrollBar` (no blank gaps, clamped offsets, top alignment on page change/resize), anti-truncation measurement via `TextRenderer.MeasureText`, WCAG AA contrast checks.
- Localized text moved into `WizardStrings`; page shells and status/action messages no longer hardcode UI strings in layout code.
- Fixed during implementation: PawnIO choice group mutual exclusivity with radios inside their own cards, maintenance success banner preserved after uninstall (host removed), service pill refreshed after verification, dialog details line endings/word wrap, combo box framed styling, explicit footer/panel tab indices, config action banner hidden by the old `AutoScroll` layout (resolved with the custom scrollbar), narrow collapsible header truncation (wrapping/preferred height), half-screen install/fingerprint layouts.

### Follow-up UX revision (requested by the user after the first visual test, 22/12/2026)

| User request | Resolution |
|---|---|
| First page scroll bug: scrolling up left empty space and content slid oddly | Replaced WinForms `AutoScroll` with explicit `VScrollBar` + `Content.Bounds` positioning in `WizardPage`; offset clamped, content top/bottom padding preserved, tested with wheel up/down and resize. |
| Make “Obbligatorio” and similar labels clearer and distinctly coloured | Added `BadgeKind`/`WizardBadge`/`StatusBanner` badge support and `campo obbligatorio` pill: Required red, Choice amber, Action blue, Optional grey, Recommended blue; contrast tested at WCAG AA. |
| First page resize left white gaps at sides/top; remove **Sicurezza e limiti** from wizard and put details prominently in README/docs | Content width/left recalculated on every layout and resize; removed security card and strings from the wizard; added a prominent **Security and limits** section to `README.md` and updated `docs/install.md` section 12 and section 2. |
| Config page “Cosa devi fare ora — obbligatorio” not immediately visible; make **Reti private rilevate sul PC** more prominent with visual check on **Ricontrolla rete e porta** | Action banner is the first element of the page and pages reset to top on entry; network section is a tinted `InfoBack`/`AccentBorder` card with `ChecklistRow` that turns green **Rete e porta verificate** / red **Configurazione da correggere** and a footer confirmation. |
| PawnIO page: when continuing without PawnIO, make “device PawnIO già rilevato su questo PC” much more evident | Prominent green `StatusBanner` inside the **Continua senza PawnIO** card plus green-tinted device status card when the device is present. |
| Install page responsiveness when snapped to right half (~960 px) | Structured summary rows replace a dense block; responsive widths tested at 960×1000 and small sizes; half-screen screenshot added. |
| Fingerprint page: for non-experts clarify what to do, why and how | Added **Perché serve** card, fingerprint card with validity note, **Cosa devi fare (3 passi)** card with concrete editor/Address values, dynamic renewal warning and collapsible legacy CA cleanup. |
| HomeCanvas page steps/summary too dense: add a page with steps + summary, clickable checklist, importance by colour/bold/italic | Added page 7 **Passi** with `WizardStepItem` clickable checklist, progress counter, importance badge/styles and collapsible token-free summary with copy/open buttons. |
| Maintenance page “Dettagli tecnici e log sanificato” unreadable at narrow width | Collapsible header uses full width, wrapping/measured preferred height and clickable toggle; verified at 960×1000 and minimum width in tests and half-screen screenshot. |

### Tests (`host/PFMonitor.Setup.Tests/`, `host/tests/`)

- Updated `WindowsProbeTests.cs` for the 8-page structure and custom page scroll properties; kept the 9 probe/form tests.
- `WizardFormTests.cs` now has 28 tests: construction/layout/accessibility, 150% and 200% DPI at minimum size without overflow or clipping, WCAG AA contrast (palette + badge colours), dialog safe default/layout, custom controls/stepper compact/checkbox click/step item click, page navigation flow over 8 pages, visual tab order, invalid config errors/recovery with network check card, PawnIO choice panels and device notice, collapsible logs expand/collapse, service pill states, masked token presentation without log leakage, custom scrollbar without blank gaps, half-screen (960 px) and minimum-size responsive layout with readable collapsible headers, badge colours/importance, fingerprint plain-language content, new steps page checklist/summary, and an env-gated (`PFMONITOR_WIZARD_SCREENSHOT_DIR`) sanitized screenshot generator (not run in CI).
- `host/tests/installer-scripts.tests.ps1`: static wizard test scans all wizard `.cs` sources, verifies app-modal dialogs default to Annulla/Chiudi, centralized theme/strings, runtime-drawn icon, 200% test hook, no `MessageBox.Show` in wizard sources, no new NuGet dependencies or remote image assets, keeping the existing token/CA/OpenSSH/PawnIO constraints.
- `host/PFMonitor.Setup.Tests/PFMonitor.Setup.Tests.csproj` remains no-dependency; tests access internals through existing `InternalsVisibleTo`.

## 4. Sanitized evidence screenshots

Generated by the env-gated test with **demo data only** (fake IPs `192.168.1.20`/`192.168.1.50`, fake fingerprint `0123456789abcdef…cdef`, demo path `C:\Users\demo`, a non-real demo token always masked and never displayed in plaintext, no real token/password/private key/certificate and no real personal IPs). Saved in [`docs/assets/wizard-45/`](assets/wizard-45/) (16 PNGs):

- `01-prerequisiti.png`, `02-configurazione.png`, `03-scelta-pawnio.png`, `04-installazione.png`, `05-impronta.png`, `06-homecanvas.png`, `07-passi-homecanvas.png`, `08-manutenzione.png` (all 8 pages, demo service state running).
- `dialog-conferma-pawnio.png` (app-modal confirmation with details block and default Annulla).
- `09-scalatura-200-pawnio.png` (PawnIO page at simulated 200% DPI on the scaled minimum window, 1520×1000).
- `10-mezzo-schermo-prerequisiti.png`, `11-mezzo-schermo-configurazione.png`, `12-mezzo-schermo-installazione.png`, `13-mezzo-schermo-impronta.png`, `14-mezzo-schermo-passi.png`, `15-mezzo-schermo-manutenzione.png` (960×1000 half-screen responsive examples).

## 5. Automated checks performed locally (22/12/2026)

| Check | Result |
|---|---|
| `dotnet test host/PFMonitor.Setup.Tests/PFMonitor.Setup.Tests.csproj -c Release --nologo` | **28/28 PASS** |
| `dotnet test host/PFMonitor.Setup.Core.Tests/PFMonitor.Setup.Core.Tests.csproj -c Release` | **75/75 PASS** |
| `dotnet test host/HomeCanvasPcStats.Tests/HomeCanvasPcStats.Tests.csproj -c Release` | **192/192 PASS** |
| `dotnet test host/HomeCanvasPcStats.Host.Tests/HomeCanvasPcStats.Host.Tests.csproj -c Release` | **30/30 PASS** |
| `dotnet test host/PFMonitor.Tray.Core.Tests/PFMonitor.Tray.Core.Tests.csproj -c Release` | **16/16 PASS** |
| `dotnet test host/PFMonitor.Tray.Tests/PFMonitor.Tray.Tests.csproj -c Release` | **8/8 PASS** |
| `powershell -NoProfile -ExecutionPolicy Bypass -File host/tests/installer-scripts.tests.ps1` | **22/22 PASS** |
| `dotnet build host/PFMonitor.Setup/PFMonitor.Setup.csproj -c Release --nologo` | **PASS**, 0 warnings / 0 errors |
| `powershell -NoProfile -ExecutionPolicy Bypass -File host/build-wizard.ps1` | **PASS**, single self-contained single-file `win-x64` `PFMonitor.Setup.exe` (129,475,946 bytes, file version `0.1.0.0`, SHA-256 `7a7148564ec6265fcdaf8d23c8dc5cd914987fbca335a916307184159493d23f`; artifact not committed) |
| Sanitized screenshots regeneration (`PFMONITOR_WIZARD_SCREENSHOT_DIR=… dotnet test … --filter ScreenshotEvidence`) | **PASS**, 16 PNGs in `docs/assets/wizard-45/` |
| GitHub Actions CI (run `51087985950`: Safety and tools, Core tests Ubuntu, Widget compatibility, Host build and tests Windows) | **PASS** on the implementation commit (`42db18d`) |
| Python test suites (`tools/test_build_package.py`, `tools/test_export_custom_widget.py`, …) | **not run locally** because Python is not installed on this PC; passed in CI |

## 6. Documentation updated

- `README.md`: prominent **Security and limits** section (TLS pinning without CA on the Pi, firewall restricted to the exact Pi IP on Private profile, non-administrator service/tray, PawnIO ACL and verified optional download, token/secrets handling, known limits incl. sleep/wake, 12–24 h and memory follow-up #49); quick-start wizard description updated for the 8-step flow and new UX features.
- `docs/install.md`: section 2 updated for the 8-step wizard, immediate config action banner and network check card, PawnIO device notice, structured install summary, plain-language fingerprint page (why/card/3 steps/collapsible legacy cleanup), new Passi page and section 12 wording; security/limits remain detailed in section 12.
- `docs/development.md`: implementation notes updated for the 8-step flow, custom scrollbar, badges, Passi page and new tests.
- `AGENTS.md`: #45 status updated for the two UX revisions and completed manual verification.

## 7. Manual verification on real PC and Raspberry Pi — completed

On 22/12/2026 the user visually tested the rebuilt single-file `PFMonitor.Setup.exe` on the real Windows PC/Pi and confirmed the aesthetics and responsive behaviour were good. The user then verified the full 8-page flow and maintenance on the real target, including running **Verifica (-Verify)** from the wizard with a positive **OK** result, and confirmed everything was OK. The reused installer/verification/uninstall scripts are the same already verified flows from #39/#58/#43/#44; no regression in security, secret handling or idempotency was observed.

- [x] Launch the rebuilt single-file `PFMonitor.Setup.exe` with UAC and navigate all 8 pages (default window, half-screen ~960 px and resized); visual hierarchy, 8-step stepper, service status pill, coloured badges, PawnIO choice cards and device notice, collapsible logs, copy buttons, masked token and dialogs confirmed by the user.
- [x] Verify first page scrolling up/down and resizing without blank gaps or content jumps; config page action banner and **Reti private rilevate sul PC** check visible immediately including **Ricontrolla rete e porta**; install page readability at half screen; fingerprint why/card/3 steps/legacy collapsible; new **Passi** page checklist/progress/importance styles and summary; maintenance **Dettagli tecnici e log sanificato** readable at narrow width — confirmed OK by the user.
- [x] Verify prerequisites refresh, configuration preflight (valid and invalid field highlighting), PawnIO verification/choice, installation/upgrade with `-Verify`, fingerprint copy, HomeCanvas and Passi pages and maintenance page — confirmed OK by the user.
- [x] Verify maintenance actions on the real PC/Pi — the user ran **Verifica (-Verify)** with OK outcome; the other maintenance actions reuse the unchanged verified #39/#43/#58 scripts.
- [x] Confirm no regression in security, privacy of secrets, idempotency or service resource budget, and that the README/docs security-and-limits section matches the wizard — confirmed OK by the user.
- [x] Update this section with the sanitized outcome and CI/PR status.

No token, SSH/sudo password, private key, private certificate or real secret is transcribed in this report, in the screenshots or in the logs.
