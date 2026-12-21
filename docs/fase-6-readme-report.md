# Phase 6 Report — README refresh with beautify-github-readme (#37)

- **Date:** 21/12/2026
- **Issue:** #37 — `[Fase 6][Dopo completamento] Rinnovare il README con la skill beautify-github-readme` ("Renew the README with the beautify-github-readme skill")
- **Branch:** `fase-6/readme-beautify` (created from updated `main` at `a091f9c`)
- **Status:** implementation and local verification completed; approved by the user, committed/pushed and merged in PR #53 on 21/12/2026 with green CI. At the time of #37 the repository was still private; it was made public under the MIT License in #29. No release or HomeCanvas catalogue PR was performed in #37.
- **Scope:** documentation and README visual asset only. No functional changes to host, widget, tools, tests or workflows.
- **References:** [`README.md`](../README.md), [`assets/readme/hero.svg`](../assets/readme/hero.svg), [`docs/development.md`](development.md), [`docs/install.md`](install.md), [`docs/package.md`](package.md), [`PIANO_PC_STATS.md`](../PIANO_PC_STATS.md), [`AGENTS.md`](../AGENTS.md).

## 1. Preconditions

- Updated `main` (`a091f9c`, merge of #52) with English documentation (#28) completed.
- Blocking dependencies closed: #25 (user guide), #26 (end-to-end validation), #27 (documentation and private package), #28 (English translation) and #39 (guided Windows wizard). #46 (responsive layout) is also closed.
- Skill `beautify-github-readme` (`oil-oil/beautify-github-readme`, commit `dbd18b6070ccbed50cd4d9d31fc051f6b4641a65`) loaded in **README mode** with a full redesign; visual assets are pure static SVG, no GIF/motion, no hybrid raster composition.
- At the time of #37 the repository was private; only sanitized material from the repository was used.

## 2. Project card (written before drawing)

```text
Audience: people with a Windows PC and a HomeCanvas dashboard on a Raspberry Pi who want CPU and GPU readings on a local panel; not necessarily developers.
One-sentence value: PFMonitor shows the CPU and GPU usage and temperatures of your Windows PC on a HomeCanvas panel over your private local network, with no cloud, history or remote control.
Primary proof: the repository's real widget preview (960×600, no token) followed by the verified end-to-end results on a Windows 11 PC and a Raspberry Pi running HomeCanvas 2.1.1+14.
First successful action: run the guided Windows wizard from the private package, install the public CA on the Pi via OpenSSH, enable "Widgets written in Dart" on the panel, upload the single-file Custom widget, add the PC stats tile, set Address and Token and click "Save to panel".
Visual theme: the real HomeCanvas dark tile from widgets/dms1e4_pc_stats/screenshot.png — background #0B0C10, surface #1C1D21, text #FFFFFF, accent #A6C8FF, muted #A4A5A6, stroke #353639; system UI sans-serif with monospace metadata; rounded tile geometry; calm technical composition.
```

## 3. Changes

- **`README.md`** — rewritten in English for a non-developer visitor with the sequence: hero → real proof → install and first use → core outcomes → minimal prerequisites → documentation → project status and license.
  - First screen: pure SVG hero and a plain-language explanation of what PFMonitor does and for whom.
  - Proof: real widget screenshot (no token) with accurate caption, followed by the verified-on-real-hardware summary with evidence links and documented limits (sleep/wake, duration and memory follow-up #49).
  - Install and first use: private 0.1.0 package, guided Windows wizard (`PFMonitor.Setup.exe`), public CA on the Pi via OpenSSH, **Widgets written in Dart** switch, single-file Custom widget upload, tile configuration, and the note that the HomeCanvas third-party library path `dms1e4/PFMonitor` will be available after publication (#29).
  - **Changing the tile size:** explicitly states that besides dragging the tile corner, it is recommended to change `Text size` from the web dashboard (tile editor → Widget panel → `Text size` → **Save to panel**), always from the web dashboard and not by editing files on the Pi.
  - Removed from the root README: local checks and test commands, directory tree, internal API/implementation details, internal security internals, build/package commands and raw phase status logs. These remain in [`docs/development.md`](development.md) and the existing reports.
  - No personal paths, real LAN IPs, hostnames, tokens, keys, raw logs or private data.
- **`assets/readme/hero.svg`** — new pure static SVG hero (`1200×380` viewBox, GitHub-safe): title, plain-language value and a project-native system map showing a Windows PC with CPU/GPU percentage and temperature labels connecting over HTTPS to a PC stats tile. Includes `<title>`, `<desc>`, `role="img"`, `aria-labelledby`, system fonts only, no `<script>`, no `foreignObject`, no remote resources and no filters. Palette and tile motif come from the real widget screenshot.
- **`docs/development.md`** — new developer-facing document preserving the technical content moved out of the README: repository layout, implementation overview, host data and security internals, local checks, private package, build/run commands (with placeholders), HTTPS fake host, pinned versions and project status/evidence. Links to `docs/install.md`, `docs/api.md`, `docs/package.md` and the phase reports.
- **`docs/fase-6-readme-report.md`** — this report.
- **`docs/install.md`** — reference list updated: README is now overview/proof/quick start; development details point to `docs/development.md`.
- **`docs/package.md`** — package structure updated with `assets/readme/hero.svg` and `docs/development.md`.
- **`AGENTS.md`** — first guidance bullet now points to `docs/development.md` for commands instead of `README.md`.
- **Untouched:** `widgets/dms1e4_pc_stats/screenshot.png` (real preview, no token), host, widget source, exports, tools, tests, CI workflow, package scripts.

## 4. Visual system and asset checks

```text
Palette: #0B0C10 background / #1C1D21 surface / #FFFFFF foreground / #A6C8FF accent / #A4A5A6 muted / #353639 stroke
Typography: system UI sans-serif for display and body, monospace for metadata and labels
Shape: rounded tiles (rx 16–24), 2px strokes, consistent spacing
Motif: the PC stats tile readout and the local PC → HTTPS → panel link
Composition: calm technical dark board; title on the left, system map on the right
```

- Hero rendered locally with Chrome at GitHub desktop width (`900px` CSS width) and mobile width (`360px`); text does not clip or overlap, essential hero labels are at least 18 SVG units and the title is 72 units.
- Contrast checked on the dark background supplied by the SVG; works on GitHub light and dark page backgrounds.
- Widget screenshot embedded directly from `widgets/dms1e4_pc_stats/screenshot.png` with descriptive alt text; it is a real repository artifact without token.
- `python3 scripts/audit_readme.py README.md` (skill script): **OK**, local images checked: 2, no missing images, viewBox and `<title>` present, no `<script>`/`foreignObject`.
- Local link check: all relative links in `README.md`, `docs/development.md`, `docs/install.md` and `docs/package.md` resolve (after adding this report).
- Local preview: README rendered at GitHub content width and hero inspected at 900px and 360px; first screen explains the project and shows the real proof immediately.

## 5. Repository checks performed locally

| Check | Result |
|---|---|
| `python3 scripts/audit_readme.py README.md` (skill) | **PASS** — 2 local images checked, SVG basics passed |
| `python3 tools/catalogue.py check` | **PASS** — 1 add-on checked, no errors |
| `python3 tools/test_catalogue.py` | **PASS** — 20/20 |
| `python3 tools/test_fake_host.py` | **PASS** (exit 0; 1 test skipped in this environment) |
| `python3 tools/export_custom_widget.py --check` | **PASS** — export current and valid (85,338 bytes) |
| `python3 tools/test_export_custom_widget.py` | **PASS** — 7/7 |
| `python3 tools/test_build_package.py` | **PASS** — 10/10 |
| Local relative-link check (README and touched docs) | **PASS** |
| Sensitive-pattern check on README and hero | **PASS** — no private paths, LAN IPs, tokens, keys or certificates |

No host/widget/tool/workflow code was modified. CI checks (`Safety and tools`, `Widget compatibility`, `Core tests`, `Host build and tests`) will run on the PR after explicit user approval.

## 6. Acceptance criteria

- [x] English README consistent with #28 and the completed project; first screen explains what PFMonitor does and who it is for, with concrete value before details.
- [x] Real proof (widget screenshot without token and verified real-hardware results) before abstract claims; short install/first-use path; developer details moved to `docs/development.md`.
- [x] `assets/readme/hero.svg` is GitHub-safe, accessible, coherent with the real PFMonitor/HomeCanvas identity and verified with `audit_readme.py` and local preview at 900px and 360px.
- [x] No token, secret, key, personal path, raw log or private data in README, assets or screenshot (repository private at the time of #37).
- [x] Explicit user approval of local preview and diff; then commit/push/PR with `Refs #37`/`Closes #37`, CI green and applicable checks passing (PR #53, merged 21/12/2026).
- [x] No publication, public release or HomeCanvas catalogue PR performed in #37; publication and library verification remained in #29 with separate explicit approval.

## 7. Actions after approval (completed)

1. Committed the changes on `fase-6/readme-beautify`, pushed and opened PR #53 to `main` with `Refs #37` and `Closes #37`; merged after approval on 21/12/2026.
2. Required CI checks green (`Safety and tools`, `Widget compatibility`, `Core tests`, `Host build and tests`).
3. Repository visibility was left unchanged in #37; visibility change and library verification were handled separately in #29 after explicit approval, without a release (tracked in #42) or a HomeCanvas catalogue PR.
