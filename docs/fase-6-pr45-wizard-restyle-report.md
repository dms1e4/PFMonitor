# Phase 6 Report — Guided Windows wizard restyling (#45)

- **Date:** 22/12/2026
- **Issue:** #45 — graphical and UX restyling of the Windows wizard `PFMonitor.Setup.exe`
- **Branch:** `fase-6/restyling-wizard` (from up-to-date `main`)
- **Status:** design proposal approved by the user, implementation completed, automated checks and single-file publishing completed, sanitized screenshots added; **manual verification on the real PC/Raspberry Pi and CI/PR completion pending** (see section 6).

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

- `WizardTheme.cs`: approved palette, system fonts, local app icon generation, GDI+ path/contrast helpers.
- `WizardControls.cs`: custom controls — `WizardButton` (rounded, variants, hover/pressed/focus/disabled), `WizardCard`, `StatusBanner` (Info/Success/Warning/Error with icon + headline + body), `ChecklistRow`, `WizardCheckBox` (wrapped text, focus ring), `FieldFrame` (rounded fields with focus/error borders), `CollapsibleSection`, `WizardStepper` (7 steps, full or compact mode), `ServiceStatusPill`, `BrandMark`, `WizardPage` (centered scrollable page with recalculated vertical layout and visual tab order).
- `WizardDialog.cs`: coherent app-modal info/confirmation dialog with safe default (`AcceptButton = CancelButton = cancel`), initial focus on Annulla/Chiudi, scrollable details, accessible names.
- `WizardStrings.cs`: centralized Italian UI strings, including accessible names and dynamic messages, ready for the future English translation (#28).
- `WizardForm.cs`, `WizardForm.Layout.cs`, `WizardForm.Logic.cs`: rewritten shell, page builders, responsive layout methods and unchanged business/security logic.
- `WizardForm` shell: native resizable window (default 1180×820; minimum 760×500 logically, scaled with DPI), header with vector mark, kicker/title/subtitle and local service-status pill, 7-step progress strip, centered cards with action banner (`Cosa devi fare ora — Obbligatorio / Scelta richiesta / Azione richiesta / Opzionale`) and footer with **Indietro** / status / **Avanti** (contextual `Manutenzione`/`Chiudi`).
- Pages:
  1. **Prerequisiti**: action card, prerequisite checklist rows with status icons (package/scripts, published host hash/version, private network, PawnIO device, existing host configuration, optional missing files), refresh button, collapsible sanitized technical log, security summary card.
  2. **Configurazione**: action banner, top preflight status banner (green valid / red errors with field highlighting), 2-column responsive form card (stacks at narrow widths), token card with custom checkbox and hints, detected networks card, recheck button.
  3. **PawnIO**: two selectable cards with radio buttons, only the selected card expands its content (install card: explanation, official links, verified data, guided download, path selection, verification, install confirmation; skipped card: `cpu.temp n/d` explanation and device note), device status card.
  4. **Installazione**: summary card without secrets, primary/secondary actions, determinate-space progress bar, status banner, widget data card (Address / masked Token with copy buttons and fit-checked hint), readable verification result box, collapsible sanitized log (closed by default, opened automatically on error).
  5. **Impronta**: action banner, info card, fingerprint card (monospace field, **Copia impronta**, **Aggiorna**), instructions card with HomeCanvas steps and legacy CA cleanup, **Apri HomeCanvas (http://…:8090)**.
  6. **HomeCanvas**: action banner, widget data card with copy buttons, steps/summary card with **Esegui verifica (-Verify)**, **Apri HomeCanvas**, **Copia riepilogo (senza token)**, **Manutenzione...**, final verification card.
  7. **Manutenzione**: action banner, host/service/tray/fingerprint summary, action buttons (Verify, Rotate token, Renew certificate, Restart PawnIO device/service, Go to fingerprint), token card with status banner, red **Zona pericolosa** card with `-RemoveData` checkbox and **Disinstalla host (uninstall.ps1)...**, collapsible sanitized log.
- Accessibility and robustness: screen-reader names on interactive controls and status banners, visible focus rings, visual top-to-bottom/left-to-right tab order assigned on layout, keyboard-safe dialogs (Enter/Esc = Annulla/Chiudi), no `MessageBox` inside the wizard (startup errors in `Program.cs` unchanged), DPI-aware scaling (`OnDpiChanged`, minimum size scaling), vertical scroll only on pages, anti-truncation measurement via `TextRenderer.MeasureText`, WCAG AA contrast checks.
- Localized text moved into `WizardStrings`; page shells and status/action messages no longer hardcode UI strings in layout code.
- Fixed during implementation: PawnIO choice group mutual exclusivity with radios inside their own cards, maintenance success banner preserved after uninstall (host removed), service pill refreshed after verification, dialog details line endings/word wrap, combo box framed styling, explicit footer/panel tab indices.

### Tests (`host/PFMonitor.Setup.Tests/`, `host/tests/`)

- Updated `WindowsProbeTests.cs` for the new page structure; kept the 9 probe/form tests.
- New `WizardFormTests.cs` (13 tests): construction/layout/accessibility, 150% and 200% DPI at minimum size without overflow or clipping, WCAG AA contrast, dialog safe default/layout, custom controls/stepper compact/checkbox click, page navigation flow, visual tab order, invalid config errors/recovery, PawnIO choice panels, collapsible logs expand/collapse, service pill states, masked token presentation without log leakage, and an env-gated (`PFMONITOR_WIZARD_SCREENSHOT_DIR`) sanitized screenshot generator (not run in CI).
- `host/tests/installer-scripts.tests.ps1`: static wizard test updated to scan all wizard `.cs` sources, verify app-modal dialogs default to Annulla/Chiudi, centralized theme/strings, runtime-drawn icon, 200% test hook, no `MessageBox.Show` in wizard sources, no new NuGet dependencies or remote image assets, keeping the existing token/CA/OpenSSH/PawnIO constraints.
- `host/PFMonitor.Setup.Tests/PFMonitor.Setup.Tests.csproj` remains no-dependency; tests access internals through existing `InternalsVisibleTo`.

## 4. Sanitized evidence screenshots

Generated by the env-gated test with **demo data only** (fake IPs `192.168.1.20`/`192.168.1.50`, fake fingerprint `0123456789abcdef…cdef`, demo path `C:\Users\demo`, a non-real demo token always masked and never displayed in plaintext, no real token/password/private key/certificate and no real personal IPs). Saved in [`docs/assets/wizard-45/`](assets/wizard-45/):

- `01-prerequisiti.png`, `02-configurazione.png`, `03-scelta-pawnio.png`, `04-installazione.png`, `05-impronta.png`, `06-homecanvas.png`, `07-manutenzione.png` (all 7 pages, demo service state running).
- `dialog-conferma-pawnio.png` (app-modal confirmation with details block and default Annulla).
- `08-scalatura-200-pawnio.png` (PawnIO page at simulated 200% DPI on the scaled minimum window, 1520×1000).

## 5. Automated checks performed locally (22/12/2026)

| Check | Result |
|---|---|
| `dotnet test host/PFMonitor.Setup.Tests/PFMonitor.Setup.Tests.csproj -c Release --nologo` | **22/22 PASS** |
| `dotnet test host/PFMonitor.Setup.Core.Tests/PFMonitor.Setup.Core.Tests.csproj -c Release` | **75/75 PASS** |
| `dotnet test host/HomeCanvasPcStats.Tests/HomeCanvasPcStats.Tests.csproj -c Release` | **192/192 PASS** |
| `dotnet test host/HomeCanvasPcStats.Host.Tests/HomeCanvasPcStats.Host.Tests.csproj -c Release` | **30/30 PASS** |
| `dotnet test host/PFMonitor.Tray.Core.Tests/PFMonitor.Tray.Core.Tests.csproj -c Release` | **16/16 PASS** |
| `dotnet test host/PFMonitor.Tray.Tests/PFMonitor.Tray.Tests.csproj -c Release` | **8/8 PASS** |
| `powershell -NoProfile -ExecutionPolicy Bypass -File host/tests/installer-scripts.tests.ps1` | **22/22 PASS** |
| `dotnet build host/PFMonitor.Setup/PFMonitor.Setup.csproj -c Release --nologo` | **PASS**, 0 warnings / 0 errors |
| `powershell -NoProfile -ExecutionPolicy Bypass -File host/build-wizard.ps1` | **PASS**, single self-contained single-file `win-x64` `PFMonitor.Setup.exe` (129,406,314 bytes, file version `0.1.0.0`, SHA-256 `c97f9bea401dd2adb242796992d97553f0ba9c1d19045a5788a69399c0038edd`; artifact not committed) |
| Sanitized screenshots regeneration (`PFMONITOR_WIZARD_SCREENSHOT_DIR=… dotnet test … --filter ScreenshotEvidence`) | **PASS**, 9 PNGs in `docs/assets/wizard-45/` |
| Python test suites (`tools/test_build_package.py`, `tools/test_export_custom_widget.py`, …) | **not run locally** because Python is not installed on this PC; unchanged tooling/export and CI will run them |

## 6. Manual verification on real PC and Raspberry Pi — pending

This session runs in a non-administrator shell: the built `PFMonitor.Setup.exe` requires UAC elevation and real Pi actions require SSH credentials/consent, so the real PC/Pi end-to-end check has **not** been performed by the agent yet. Required before closing #45 (with the user):

- [ ] Launch the rebuilt single-file `PFMonitor.Setup.exe` with UAC and navigate all 7 pages (default window and resized); confirm visual hierarchy, stepper, service status pill, PawnIO choice cards, collapsible logs, copy buttons, masked token and dialogs (default **Annulla** / Esc).
- [ ] Verify prerequisites/prerequisites refresh, configuration preflight (valid and invalid field highlighting), PawnIO verified artifact / negative path availability, installation/upgrade with `-Verify`, fingerprint copy, HomeCanvas page and maintenance page.
- [ ] Verify maintenance actions on the real PC/Pi as appropriate (at least `-Verify`; token rotation/certificate renewal/PawnIO-service restart/uninstall with and without `-RemoveData` according to user availability, updating the tile when token/fingerprint changes).
- [ ] Confirm no regression in security, privacy of secrets, idempotency or service resource budget.
- [ ] Update this section with the sanitized outcome and CI/PR status.

No token, SSH/sudo password, private key, private certificate or real secret is transcribed in this report, in the screenshots or in the logs.
