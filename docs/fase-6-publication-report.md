# Phase 6 Report — Public repository and HomeCanvas third-party library (#29)

- **Date:** 21/12/2026
- **Issue:** #29 — `[Dopo approvazione] Pubblicare il repository e verificare l'installazione dalla libreria HomeCanvas` ("After approval: publish the repository and verify installation from the HomeCanvas library")
- **Branch / PR:** `fase-6/pubblicazione-libreria` (created from updated `main` at `1707dc9`, merge of #53); first part merged in PR #54 (`8ac91aa`), final evidence update in the follow-up PR closing #29.
- **Status:** public repository, MIT license, public index verification, clean PC path with the guided wizard #39, and HomeCanvas third-party library install/removal/update (`0.4.0` → `0.4.1`) verified on the real PC and Raspberry Pi; sanitized evidence below. No GitHub release and no official HomeCanvas catalogue PR were opened (both require separate explicit user approval).
- **Scope:** repository visibility and license, documentation consistency, HomeCanvas third-party library verification. No functional changes to host, widget logic, tools, security rules or workflows; widget metadata updated from `0.4.0` to `0.4.1` to verify the library update path.
- **References:** [`README.md`](../README.md), [`docs/install.md`](install.md), [`docs/package.md`](package.md), [`docs/development.md`](development.md), [`LICENSE`](../LICENSE), [`THIRD-PARTY-NOTICES.md`](../THIRD-PARTY-NOTICES.md), [`PIANO_PC_STATS.md`](../PIANO_PC_STATS.md), [`AGENTS.md`](../AGENTS.md).

## 1. Preconditions and explicit approval

- Blocking dependencies #27 (documentation and 0.1.0 package), #28 (English translation) and #37 (README refresh, merged in PR #53) were closed.
- The user was explicitly asked before any visibility change and confirmed:
  - making the repository `dms1e4/PFMonitor` **public** (entire Git history), as required by #29;
  - choosing the **MIT License** for the PFMonitor source code before publication;
  - guiding the physical Pi steps (panel toggle, sign-in code, SSH/sudo password in the wizard) step by step.
- No GitHub release, tag or PR to the official HomeCanvas catalogue was created. A separate explicit confirmation is required for the catalogue PR; no release is allowed without separate explicit approval (tracked in #42).
- Only sanitized evidence is recorded: no token, password, private key or private certificate is transcribed. The token was shown only in the wizard masked field, copied once to the clipboard and read directly into the HomeCanvas configuration in memory without printing it; the clipboard was cleared immediately afterwards.

## 2. Public repository, license and public index

- `LICENSE` added with the standard MIT License text (`Copyright (c) 2026 Simone`).
- Repository visibility changed from private to public with GitHub CLI after the explicit approval; GitHub API reports `visibility: PUBLIC`, `isPrivate: false`.
- Public index read **without authentication** from `https://raw.githubusercontent.com/dms1e4/PFMonitor/catalogue/index.json`: HTTP 200, 1004 bytes.
  - `schema: 1`, `repo: dms1e4/PFMonitor`, `commit: 1707dc916afbd8bdaa7c4588755123fcdce2e240` (matches `main` before this PR);
  - add-on `dms1e4_pc_stats` (`PC stats`, version `0.4.0`, kind `dart`, type `dms1e4_pc_stats`, category `Home lab`, `minApp` `2.1.1`, screenshot present);
  - file SHA-256 and sizes against the commit tree:
    - `dms1e4_pc_stats.dart`: 75050 bytes, SHA-256 `e82c24ae17e78d657c02b33f17b1d1425879676fe341ba18430a3bdeca4c2c64`;
    - `pc_stats_api.dart`: 10143 bytes, SHA-256 `175f8fe9413fcbdf1539436bf3567182b3bd736f83d32574ece6389e9137a28a`;
  - raw files `addon.json` and `screenshot.png` fetched without authentication and matched the repository bytes.
- The `catalogue` branch is maintained by the existing `publish` CI job on `main` (only that job has `contents: write`). After PR #54 merged (`main` `8ac91aa3313532dc588e92b8661386aa2309cf0f`), the workflow regenerated the catalogue branch (commit `79de256b647c87db9837794426cde2b93fb233c4`) and the raw index was read again without authentication: HTTP 200, 1027 bytes, `commit: 8ac91aa3313532dc588e92b8661386aa2309cf0f`, add-on `dms1e4_pc_stats` version `0.4.1` with updated description; file SHA-256 and sizes matched `main` (`dms1e4_pc_stats.dart` `e82c24ae…` 75050 bytes; `pc_stats_api.dart` `175f8fe9…` 10143 bytes). The CI run on `main` completed with all checks green (`Safety and tools`, `Widget compatibility`, `Core tests`, `Host build and tests`, `Publish the catalogue`). The final closure PR triggers the same workflow; the final index is re-verified in the issue after merge.
- **Official catalogue collision check** against `vwillcox/HomeCanvas-Widgets` `catalogue/index.json` (commit `749b5485fc8ff505a5d541738976331b91a7494c`, 76 add-ons): no add-on id `dms1e4_pc_stats`, no widget type `dms1e4_pc_stats`, no name `PC stats`. HomeCanvas reports the library with `count: 1`, `hidden: 0`.

## 3. Clean PC path with the guided Windows wizard (#39)

The private package prepared in #27 was verified (`PFMonitor-0.1.0-private.zip`, SHA-256 `b150ff904e9494ccb3a3845dc11103887e7d5013bbcfbd77077150482005d10a`, matching the `.sha256` sidecar; clean extraction; `tools/verify-package.ps1` output `OK: pacchetto PFMonitor 0.1.0 verificato.`, 139 files, host `0.1.0` SHA-256 `b62b11a3…`, wizard `0.1.0.0` SHA-256 `7b6f46b9…`, host ZIP SHA-256 `3340f627…`). The package itself was built in #27 while the repository was still private and contains widget `0.4.0`; it was used only for the PC-side wizard path.

- The previously installed host was removed from the PC with `host\uninstall.ps1 -RemoveData` from the extracted package (exit code 0; `C:\Program Files\HomeCanvasPcStats` and `C:\ProgramData\HomeCanvasPcStats` removed), leaving `C:\ProgramData\HomeCanvasPcStats` and the firewall rule absent before the test. The PawnIO device `ROOT\PAWNIO\0000` was already present and was not installed or modified.
- Started `host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe --root <extracted package>`; UAC accepted by the user.
- Wizard configuration: panel IP `192.168.1.221`, PC IP `192.168.1.213`, SSH user `semos`, port `8765`, **Genera un nuovo token** selected.
- PawnIO page: explicit choice **Continua senza PawnIO** ("Continue without PawnIO"); the wizard installed/dowloaded no PawnIO and `install.ps1` applied/verified the restricted ACL for the service account on the device already present.
- **Installa / aggiorna host**: installation and post-installation verification completed; the service is listening on `192.168.1.213:8765` (`LISTEN` on TCP/8765). The token was shown only once in the masked field with the copy button.
- **Installa CA sul Pi (OpenSSH)...**: interactive OpenSSH window completed with exit code 0; only public `ca.crt` and `tools/install-panel-ca.sh` were transferred; script output `OK: certificato pubblico CA installato in /usr/local/share/ca-certificates/pfmonitor-host-ca.crt...` and HomeCanvas restart; OpenSSH window closed with ENTER.
- **Esegui verifica (-Verify)** on the final page: outcome OK (service, firewall restricted to exact panel IP/Private profile, certificates/CA, PawnIO ACL and `/v1/health` over HTTPS with TLS verification).
- The wizard was left open while configuring the tile; its Address was `https://192.168.1.213:8765` and the token was copied once with **Copia token** and read from the clipboard by the verification script without being displayed or written to disk; clipboard cleared.

## 4. Raspberry Pi preparation and HomeCanvas sign-in

- Target: Raspberry Pi `192.168.1.221` (`raspi-canvas`), HomeCanvas `2.1.1+14` at pinned `app-ref` `9e3b4403e61d722f379c78db761808f8e75b4a03`, editor `http://192.168.1.221:8090`.
- Signed in to the editor through the panel sign-in code: `POST /api/session/code` displayed a six-digit code on the physical panel for 120 s; the code (never recorded) was entered via `POST /api/session`, returning `{"signedIn":true}` and a session cookie. The session was kept only in a temporary file outside the repository and removed at the end.
- The panel's **Widgets written in Dart** switch was already enabled: `/api/dashboard` reported `codeWidgets: true` and `/api/addons?fresh=1` reported `codeAllowed: true`, `canBuild: true`.
- Clean state of the add-on:
  - removed the old single-file Custom widget `dms1e4_pc_stats_custom` with `DELETE /api/widgets/code?name=dms1e4_pc_stats_custom`; build action `remove`, steps `checking` → `building` → `restarting`, state `ok` after 272 s; `/api/widgets/build` installed list `['pomodoro']` only;
  - removed the old PC stats tile from the dashboard with `PUT /api/dashboard` (test page removed; other pages and widgets untouched);
  - `/api/addons?fresh=1` had `libraries: []` and no `dms1e4_pc_stats` add-on.

## 5. Third-party library installation, tile and live data

- Added the library via `POST /api/addons/libraries {"repo":"dms1e4/PFMonitor"}` (same operation as **Add-ons → Third-party libraries → Add library**):
  - response `libraries: [{"repo":"dms1e4/PFMonitor","url":"https://github.com/dms1e4/PFMonitor","count":1,"hidden":0}]`;
  - `dms1e4_pc_stats`: name `PC stats`, version `0.4.0`, kind `dart`, type `dms1e4_pc_stats`, `source: dms1e4/PFMonitor`, `official: false`, `listed: true`, `installed: null`, `leftOut: null`, `compatible: true`;
  - screenshot URL from the public commit (`raw.githubusercontent.com/dms1e4/PFMonitor/1707dc91.../widgets/dms1e4_pc_stats/screenshot.png`);
  - the pinned Add-ons page labels non-official add-ons `Untested - from dms1e4/PFMonitor` (template `web.addons.untested` in `assets/dashboard/addons.html`), so **PC stats** appears as untested/unverified and the Dart toggle is on.
- Downloaded from the library: `POST /api/addons/install {"ids":["dms1e4_pc_stats"]}`:
  - HomeCanvas built the library reference `dms1e4_pc_stats@dms1e4/PFMonitor`, action `addons`;
  - steps: `checking` (5 s) → `building` (15 s) → `restarting` (251 s) → `ok`/`done` (256 s); fetch and SHA-256 checks are done by the panel builder against the public index; panel restarted;
  - after install `/api/addons?fresh=1`: `installed: "0.4.0"`, `source: dms1e4/PFMonitor`, `official: false`, `leftOut: null`, `update: false`; `/api/schema` includes widget type `dms1e4_pc_stats` (`PC stats`, default 3×3, minimum 2×2, `fitsItself: true`, options `address`, `name`, `refresh`, `token`).
- Tile added on a new test page (page index 3; other pages untouched) with options Address `https://192.168.1.213:8765`, Name `PC casa`, Refresh `2`, Token (masked in GET; set from the wizard clipboard in memory). `GET /api/dashboard` returned the tile with token masked; `/api/render` (960×600 PNG, 32929 bytes) showed the real tile with `PC casa`, `Aggiornato ora`, CPU 8% / 34 °C and GPU 2% / 41 °C (no token in the render).
- On the physical panel, the user visually confirmed the new tile on the fourth page shows live CPU/GPU values with no errors, no overflow and no token visible.
- **Update and removal checks:**
  - removal: `DELETE /api/addons?id=dms1e4_pc_stats` started `addon-remove` → `ok`/`done` in 253 s; `/api/addons?fresh=1` then showed `installed: null`, `listed: true`, `source: dms1e4/PFMonitor`; `/api/schema` no longer contained `dms1e4_pc_stats`; the library remained with `count: 1`, `hidden: 0`; the test tile kept its settings in the dashboard config;
  - reinstall: `POST /api/addons/install {"ids":["dms1e4_pc_stats"]}` built `dms1e4_pc_stats@dms1e4/PFMonitor` again in 266 s (`ok`/`done`); `/api/addons` showed `installed: "0.4.0"` and `/api/schema` contained the widget type again.

## 6. Documentation consistency

Updated in this PR for the public path (English, consistent with #28 and the guided wizard #39):

- [`README.md`](../README.md) (public MIT preview, primary third-party library quick start, Custom widget fallback, package/release note, links and license section);
- [`docs/install.md`](install.md) (reference versions, wizard/package path, section 7.3 path comparison, section 7.8 library path with Untested label and update/removal, checklist, maintenance, troubleshooting, uninstall, security and references);
- [`docs/package.md`](package.md) (public repository/MIT note, package provenance and availability, license section, widget library path);
- [`docs/development.md`](development.md) (layout with `LICENSE` and this report, public repository status, evidence links);
- [`docs/fase-6-readme-report.md`](fase-6-readme-report.md) (status closed/merged in PR #53 at the time of #37);
- [`PIANO_PC_STATS.md`](../PIANO_PC_STATS.md) and [`AGENTS.md`](../AGENTS.md) (public repository, MIT license, gathered approvals, current open items);
- [`THIRD-PARTY-NOTICES.md`](../THIRD-PARTY-NOTICES.md) (PFMonitor MIT license and public repository).

## 7. Update verification and final index

- Widget metadata was updated to `0.4.1` (description clarified to mention the HomeCanvas panel) in `widgets/dms1e4_pc_stats/addon.json`; PR #54 merged and the public `catalogue` index was regenerated for `main` `8ac91aa` with version `0.4.1` (verified HTTP 200 without authentication, commit and SHA-256 matching `main`, see section 2).
- On the real Pi, with `0.4.0` installed from the library, `/api/addons?fresh=1` (same as **Look again**) reported: `version: "0.4.1"`, `installed: "0.4.0"`, `update: true`, `source: "dms1e4/PFMonitor"`, `official: false`, `leftOut: null`.
- Clicking **Update** (`POST /api/addons/install {"ids":["dms1e4_pc_stats"]}`) started build `dms1e4_pc_stats@dms1e4/PFMonitor`, action `addons`: `checking` (5 s) → `building` (15 s) → `restarting` (158 s) → `ok`/`done` (163 s total). HomeCanvas verified the files against the new index SHA-256, rebuilt and restarted.
- After update `/api/addons?fresh=1` reported `installed: "0.4.1"`, `version: "0.4.1"`, `update: false`, `leftOut: null`, `source: "dms1e4/PFMonitor"`, `official: false`; `/api/schema` contains `dms1e4_pc_stats` again.
- The existing tile on the fourth page continued to work: `/api/render` (960×600 PNG, 35944 bytes) showed `PC casa`, `Aggiornato ora`, CPU 12% / 40 °C and GPU 2% / 53 °C (no token); the user visually confirmed on the physical panel that the tile still shows updated values after the update.
- The final closure PR regenerates the `catalogue` index from the final `main` commit through the same `publish` CI job; after merge the public index is fetched without authentication and compared again with the final `main` commit and file SHA-256 (recorded in issue #29).

## 8. Security, sanitization and limits

- No token, password, private key, private certificate, editor session cookie or personal path is included in this report or repository artifacts.
- The token exists in memory in the wizard/Host/HomeCanvas only as designed; HomeCanvas still stores it in plaintext in its own configuration on the Pi (documented behavior). The verification script read it from the clipboard only to set the tile option and never printed or saved it; the clipboard was cleared.
- Only the public `ca.crt` and `tools/install-panel-ca.sh` were transferred to the Pi; no private key was copied or committed.
- No change to TLS verification, firewall scope, PawnIO policy/HVCI/driver blocklist, service account or HTTP-only fallback.
- No GitHub release, public download, official catalogue PR or catalogue modification outside the existing CI publish workflow was performed.

## 9. Acceptance criteria

- [x] Repository public only after explicit user approval; public index valid and verifiable (HTTP 200 without authentication, commit and SHA-256 checked for `1707dc9` and `8ac91aa`; final index re-checked after closure PR merge).
- [x] Third-party library installation verified on the real Pi with sanitized evidence, including code sign-in, Dart toggle on the panel, rebuild/restart, tile configured and working; removal and update verified; no official catalogue collision.
- [x] Final path consistent with guided Windows wizard #39 and translated documentation/guide (#28).
- [x] No public release or official HomeCanvas catalogue PR without separate explicit approval; no secrets in evidence or artifacts.
