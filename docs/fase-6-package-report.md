# Report Fase 6 — Documentazione finale e pacchetto privato (#27)

- **Data:** 21/12/2026
- **Issue:** #27 — `[Fase 6] Preparare documentazione e pacchetto privato`
- **Branch:** `fase-6/documentazione-pacchetto`
- **PR:** #51
- **Stato:** documentazione finale e pacchetto privato `PFMonitor-0.1.0-private.zip` preparati e verificati; prova di installazione da estrazione pulita con i comandi manuali documentati e probe del wizard sul pacchetto verificati; repository **ancora privato**, nessuna pubblicazione, release pubblica, modifica di visibilità o PR al catalogo HomeCanvas eseguita. Evidenze solo sanificate: nessun token, password, chiave privata o certificato privato nel pacchetto, nei log o in questo report.
- **Riferimenti:** [`docs/package.md`](package.md), [`docs/install.md`](install.md), [`docs/api.md`](api.md), [`THIRD-PARTY-NOTICES.md`](../THIRD-PARTY-NOTICES.md), [`docs/fase-5-e2e-report.md`](fase-5-e2e-report.md), [`docs/fase-5-wizard-report.md`](fase-5-wizard-report.md).

## 1. Obiettivo e vincoli

La Fase 6 (#27) completa la documentazione dopo la validazione end-to-end (#26) e prepara il pacchetto privato con sorgenti, host self-contained `win-x64`, wizard Windows guidato (#39), ZIP self-contained dell'host, versione, SHA-256, avvisi/licenze di terze parti, riferimenti PawnIO (artefatto **non incluso**) e procedura di installazione e ripristino. Le garanzie di sicurezza restano invariate: solo HTTPS con verifica TLS, firewall ristretto all'IP esatto del Pi e profilo `Private`, servizio non amministratore `NT SERVICE\HomeCanvasPcStats`, nessun `LocalSystem`, nessun fallback HTTP, nessun port forwarding, nessuna modifica a HVCI/blocklist driver, nessun download o inclusione silenziosa di PawnIO, token mai scritto in log/file/riepiloghi del wizard né nel pacchetto.

Vincolo rispettato: il repository `dms1e4/PFMonitor` resta **privato**; nessuna release pubblica, nessun cambio di visibilità e nessuna PR al catalogo HomeCanvas sono stati eseguiti (la pubblicazione e la verifica della libreria di terze parti restano in #29, la release GitHub in #42, entrambe solo dopo approvazione esplicita dell'utente).

## 2. Modifiche

- **`VERSION`** (`0.1.0`) e coerenza con `<Version>` di `host/HomeCanvasPcStats/HomeCanvasPcStats.csproj` e `host/PFMonitor.Setup/PFMonitor.Setup.csproj` verificata da test e pacchetto.
- **`THIRD-PARTY-NOTICES.md`** e **`licenses/`**: avvisi/licenze di LibreHardwareMonitorLib `0.9.6` (MPL-2.0) e delle dipendenze incluse nell'host self-contained (BlackSharp.Core, DiskInfoToolkit, RAMSPDToolkit-NDD, HidSharp Apache-2.0, Mono.Posix.NETStandard, pacchetti e runtime .NET MIT), runtime .NET/Windows Forms del wizard, componenti derivati da HomeCanvas-Widgets (MIT) e **riferimenti a PawnIO senza alcun artefatto** (versione verificata 2.2.0, SHA-256 `1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032`, versione file `2.2.0.0`, firma `namazso.eu`; licenza/ridistribuzione dell'artefatto non verificate né approvate, quindi non incluso).
- **`tools/build_package.py`**: creazione e verifica del pacchetto privato; legge solo i file tracciati da git (contenuto canonico dall'indice, quindi LF per i testi e pacchetto riproducibile sugli stessi input), aggiunge host, wizard e ZIP self-contained `host/artifacts/packages/HomeCanvasPcStats-0.1.0-win-x64.zip`, genera `SHA256SUMS.txt`, rifiuta file vietati (PawnIO, `ca.key`/`server.key`/`server.crt`/`ca.crt`, `token.json`/`config.json`/`install.json`, `*.pfx`/`*.p12`/`*.pdb`, `bin/obj`, `.git`, fonti non tracciate), chiavi/certificati PEM incorporati e CR in `install-panel-ca.sh`; crea `dist/PFMonitor-0.1.0-private.zip` e `dist/PFMonitor-0.1.0-private.zip.sha256`, poi lo estrae in una cartella temporanea e lo verifica. `--verify` verifica archivio o cartella estratta (incluso il confronto host/ZIP host).
- **`tools/verify-package.ps1`**: verifica sul campo di una cartella estratta senza privilegi di amministratore: `VERSION` e versioni dei progetti, `SHA256SUMS.txt`, assenza di file mancanti/aggiunti/vietati, fine riga LF di `install-panel-ca.sh`, `HomeCanvasPcStats.exe --version`, versione file del wizard, corrispondenza dell'eseguibile con lo ZIP self-contained; stampa versione e SHA-256 di host, wizard e ZIP host.
- **`tools/test_build_package.py`**: 10 test su creazione, verifica, riproducibilità, rilevamento di manomissioni/file mancanti/aggiunti/sidecar errato, rifiuto di PawnIO/chiavi/certificati/CRLF/versione incoerente/binari mancanti, inclusione dei soli file tracciati e metadati reali del repository.
- **Documentazione:** `README.md` (stato Fase 6, pacchetto privato, comandi, struttura, sicurezza), `docs/api.md` (versione host `0.1.0` nell'esempio `/v1/health`), `docs/install.md` finalizzata per il pacchetto privato (verifica checksum/provenienza, versione e SHA-256, assenza di aggiornamento automatico, wizard #39, scelta PawnIO, Custom widget vs libreria, troubleshooting, aggiornamenti, ripristino da pacchetto pulito, sicurezza), nuovo `docs/package.md` con contenuto, creazione, verifica, installazione e ripristino.
- **CI `.github/workflows/check.yml`:** `tools/test_build_package.py` nel job `safety`; nel job `host` (Windows) costruzione host/wizard, creazione del pacchetto, verifica dello SHA-256 dell'archivio e del file `.sha256`, estrazione pulita, `tools/verify-package.ps1`, `tools/build_package.py --verify`, probe del wizard sul pacchetto estratto (`PFMONITOR_PACKAGE_TEST_ROOT`) e prova di installazione/verifica/disinstallazione dell'host dalla cartella pulita usando i comandi manuali documentati.
- **`host/PFMonitor.Setup.Tests/WindowsProbeTests.cs`:** test aggiuntivo (attivo solo con `PFMONITOR_PACKAGE_TEST_ROOT`) che esegue `WindowsSystemProbe.CollectInspection` sul pacchetto estratto: file obbligatori/opzionali presenti, host `0.1.0`, hash coerente. I test wizard passano da 7 a 8.

## 3. Contenuto e impronte del pacchetto

Pacchetto privato: `PFMonitor-0.1.0-private.zip` (estratto in `PFMonitor-0.1.0/`), accompagnato da `PFMonitor-0.1.0-private.zip.sha256`; all'interno `VERSION` = `0.1.0` e `SHA256SUMS.txt` con l'impronta SHA-256 di tutti i file. L'hash dell'archivio è riportato nel file `.sha256`, nella PR #51 e nella issue #27 (non può essere incluso in un file contenuto nell'archivio stesso).

| Artefatto | Versione | Dimensione (byte) | SHA-256 |
|---|---|---:|---|
| `host/artifacts/publish/win-x64/HomeCanvasPcStats.exe` | `0.1.0` (file `0.1.0.0`) | 96.172.356 | `b62b11a329db5eb590cc16ce0459c08d0bc0d252d36e9529939030a47f1e83ef` |
| `host/artifacts/publish/wizard-win-x64/PFMonitor.Setup.exe` | `0.1.0` (file `0.1.0.0`) | 129.090.922 | `7b6f46b98f8bc9e6a773ae6f7932a0303a66965125d4d8fe6cd32b34dcda8bc6` |
| `host/artifacts/packages/HomeCanvasPcStats-0.1.0-win-x64.zip` (contiene solo `HomeCanvasPcStats.exe`) | `0.1.0` | 39.772.132 | `3340f627a3377100c6773f40c32c1d58723367d505e7d3ca8f2b2c71ff961f92` |

Gli eseguibili sono stati ripubblicati localmente il 21/12/2026 con i comandi documentati (`host/build.ps1`, `host/build-wizard.ps1`) da questo branch: sorgenti di host e wizard invariate rispetto a #26/#39 (le modifiche #27 sono solo documentazione, packaging, test e CI), quindi il comportamento verificato end-to-end in #26 resta valido. I file hanno impronte diverse dalla build del 20/12/2026 perché la pubblicazione single-file non è byte-per-byte riproducibile tra build; per questo ogni pacchetto riporta i propri SHA-256 in `SHA256SUMS.txt` e nel file `.sha256`, che vanno verificati. Gli eseguibili non sono firmati Authenticode dal progetto.

## 4. Verifiche automatiche e locali (21/12/2026)

| Verifica | Esito |
|---|---|
| `python tools/test_build_package.py` | **10/10 PASS** |
| `python tools/build_package.py --out dist` | **PASS**, pacchetto creato e verificato; `SHA256SUMS.txt` copre tutti i file (inclusi host, wizard, ZIP host, script, licenze, documentazione) |
| `python tools/build_package.py --verify dist/PFMonitor-0.1.0-private.zip` | **PASS**, `OK: pacchetto PFMonitor verificato.` |
| Estrazione pulita in cartella temporanea fuori dal repository e `tools/verify-package.ps1` | **PASS**, `OK: pacchetto PFMonitor 0.1.0 verificato.`; host/wizard/ZIP host con gli hash in tabella; host `HomeCanvasPcStats 0.1.0`, wizard versione file `0.1.0.0` |
| `HomeCanvasPcStats.exe --version` dalla cartella estratta | **PASS**, `HomeCanvasPcStats 0.1.0` |
| `HomeCanvasPcStats.exe --once` dalla cartella estratta (senza privilegi amministrativi) | **PASS**, JSON schema 1 con CPU/GPU usage e GPU temp; `cpu.temp: null` con `cpu_temp_unavailable` perché l'esecuzione non privilegiata non ha l'ACL del device PawnIO (comportamento previsto) |
| `dotnet test host/PFMonitor.Setup.Tests/PFMonitor.Setup.Tests.csproj -c Release` con `PFMONITOR_PACKAGE_TEST_ROOT` = cartella pulita | **8/8 PASS** (incluso `CollectInspection_RiconoscePacchettoEstrattoSeIndicato`: pacchetto riconosciuto dal wizard, file obbligatori/opzionali presenti, host `0.1.0`, hash coerente) |
| `dotnet test host/HomeCanvasPcStats.Tests/...` (Core) | **192/192 PASS** |
| `dotnet test host/PFMonitor.Setup.Core.Tests/...` | **64/64 PASS** |
| `dotnet test host/HomeCanvasPcStats.Host.Tests/...` | **25/25 PASS** |
| `host/tests/installer-scripts.tests.ps1` | **19/19 PASS** |
| `python tools/export_custom_widget.py --check`, `test_export_custom_widget.py`, `test_catalogue.py`, `catalogue.py check` | **PASS** (export `exports/dms1e4_pc_stats_custom.dart` invariato; 7 test export, 20 test strumenti, 1 add-on) |

Test di sicurezza del pacchetto coperti da `test_build_package.py`: rifiuto di `PawnIO_setup.exe` e di artefatti PawnIO, chiavi/certificati PEM incorporati, CRLF in `install-panel-ca.sh`, versioni incoerenti, binari mancanti, file non tracciati (non entrano nel pacchetto), file vietati nella cartella di verifica, manomissione di un file, file mancanti/aggiunti, `SHA256SUMS.txt` non valido, ZIP host alterato o con voci extra e sidecar `.sha256` non corrispondente. Poiché il pacchetto include solo file tracciati da git e artefatti espliciti, non possono entrare `ca.key`, `server.key`, `server.crt`, `ca.crt`, `token.json`, `config.json`, `install.json`, `bundle/`, `.git`, `bin/`, `obj/` o file locali sporchi.

## 5. Prova da pacchetto pulito e CI

La verifica in CI (`.github/workflows/check.yml`, job `Host build and tests (Windows)`) su un runner Windows pulito, dopo aver costruito host e wizard e verificato `tools/verify-package.ps1` e il probe del wizard, estrae `PFMonitor-0.1.0-private.zip` in una cartella nuova ed esegue i comandi manuali documentati dalla cartella estratta: `host\install.ps1` (senza `-GenerateToken`, quindi nessun token stampato nei log), controllo che l'eseguibile installato in `C:\Program Files\HomeCanvasPcStats\` coincida byte per byte con quello del pacchetto, `host\install.ps1 -Verify` e `host\uninstall.ps1 -RemoveData` con verifica che `C:\Program Files\HomeCanvasPcStats` e `C:\ProgramData\HomeCanvasPcStats` siano rimossi. Il device PawnIO non è presente sul runner: `-Verify` riporta `[WARN]` atteso per PawnIO e `[OK]` per servizio, firewall, certificati/CA e `/v1/health` in HTTPS (`HTTP 200` senza token). I check CI richiesti della PR #51 sono registrati nella PR stessa.

Sul PC target la validazione end-to-end con il wizard #39 (con e senza PawnIO, CA pubblica sul Pi, Custom widget, token, TLS, firewall, manutenzione, disinstallazione) è quella di #26 ([`docs/fase-5-e2e-report.md`](fase-5-e2e-report.md)); in #27 il pacchetto è stato verificato localmente da estrazione pulita con `verify-package.ps1`, `build_package.py --verify`, `HomeCanvasPcStats.exe --version`/`--once` e probe del wizard. Lo stato del PC di prova e del Pi non è stato modificato da #27 (nessun token o certificato rigenerato sul PC, nessuna modifica al Pi).

## 6. Criteri di accettazione

- [x] Documentazione completa (`README.md`, `docs/api.md`, `docs/install.md`, `docs/package.md`, `THIRD-PARTY-NOTICES.md`, `licenses/`) e coerente con #26, wizard #39, pacchetto privato e troubleshooting; priva di segreti.
- [x] Pacchetto privato verificabile con versione (`VERSION` `0.1.0`) e SHA-256 di host e wizard (tabella §3, `SHA256SUMS.txt`, `verify-package.ps1`, `.sha256` dell'archivio), con procedura di installazione e ripristino documentata (`docs/package.md`, `docs/install.md` sezioni 2–7, 9, 11).
- [x] Verifica del checksum, estrazione pulita, probe wizard e prova di installazione/verifica/disinstallazione da pacchetto pulito con i comandi manuali documentati (CI Windows); nessun PawnIO né segreto nel pacchetto.
- [x] Documentato che il checksum rileva corruzioni/modifiche ma non sostituisce la fiducia nella provenienza e che non esiste aggiornamento automatico (`docs/package.md` §3.3, `docs/install.md` §3.3/§9.1, `README.md`).
- [x] Repository privato; nessuna pubblicazione, release pubblica o PR al catalogo HomeCanvas effettuata.

## 7. Limiti e follow-up

- La prova reale sul Pi e il percorso completo del wizard (con e senza PawnIO, CA pubblica, Custom widget, token) restano le evidenze di #26/#39; in #27 non sono stati ripetuti perché il pacchetto non modifica codice funzionale e lo stato del PC/Pi non è stato toccato.
- #28 (traduzione inglese di tutta la documentazione), #37 (README con skill `beautify-github-readme`), #29 (pubblicazione, libreria di terze parti e PR catalogo dopo approvazione esplicita), #42 (release GitHub 0.1.0 dopo approvazione), #43–#45 e #49 restano aperti.
- I testi delle licenze di terze parti sono inclusi in `licenses/`. Il repository non dichiara ancora una licenza propria per i sorgenti PFMonitor: la scelta va fatta prima della pubblicazione (#29/#42).
