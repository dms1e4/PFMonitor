# PFMonitor — Widget HomeCanvas “PC stats”

Monitoraggio locale delle metriche di un PC Windows (CPU %, temperatura CPU, GPU %, temperatura GPU) mostrate in un widget HomeCanvas sul Raspberry Pi. Il progetto è un monorepo privato; il piano di riferimento è [`PIANO_PC_STATS.md`](PIANO_PC_STATS.md), la guida utente passo-passo è [`docs/install.md`](docs/install.md) e il pacchetto privato è descritto in [`docs/package.md`](docs/package.md).

## Stato: Fase 6 — documentazione finale e pacchetto privato (#27) completati; restano aperte #28 (traduzione inglese), #37 (README con skill beautify), #29 (pubblicazione e libreria di terze parti solo dopo approvazione esplicita), #42 (release 0.1.0) e i follow-up #43–#45 e #49

- **Fase 3 — base host (#20, chiusa), setup guidato host/CA (#23, chiuso) e ACL PawnIO/temperatura CPU (#22, chiusa) completati.**
- **Fase 4 — widget HomeCanvas (#21, chiusa), onboarding/messaggi azionabili/Custom widget single-file (#24, chiusa) e rifacimento grafico/layout responsive (#46, chiusa il 20/12/2026 con verifica visiva sul Pi reale, PR #48) completati.**
- **Fase 5 — guida utente multi-dispositivo (#25, completata), wizard Windows guidato (#39, completato e verificato il 20/12/2026 su PC/Pi reali con evidenze in `docs/fase-5-wizard-report.md`) e validazione end-to-end (#26, completata il 21/12/2026 con evidenze in `docs/fase-5-e2e-report.md` e limiti ambientali documentati: sleep/wake e durata 12–24 h tracciati nel follow-up #49).**
- **Fase 6 — documentazione finale e pacchetto privato (#27):** `PFMonitor-0.1.0-private.zip` con sorgenti, host self-contained `win-x64`, wizard #39, ZIP self-contained dell'host, `VERSION`, `SHA256SUMS.txt`, avvisi/licenze di terze parti, riferimenti PawnIO (artefatto **non incluso**) e documentazione finalizzata; verifica con `tools/build_package.py --verify` e `tools/verify-package.ps1`. Il repository resta **privato**: nessuna release pubblica, cambio di visibilità o PR al catalogo HomeCanvas sono stati eseguiti. #27 è la issue completata; #28 è la prossima avviabile, #37 segue #28 e #29 richiede approvazione esplicita.

- **Esito #20 (19/12/2026):** servizio, API HTTPS, token, installer/uninstaller e firewall verificati sul PC e sul Pi reali; evidenze sanificate in [`docs/fase-3-report.md`](docs/fase-3-report.md). Il budget risorse è stato rivisto con approvazione esplicita dell'utente: working set ≤ 80 MB, private bytes ≤ 25 MB, CPU media < 0,5% al polling ogni 2 s e ≈ 0 a riposo. Lo stato di test sul PC è stato ripulito.
- **Setup guidato host/CA e verifica (#23, 19/12/2026):** `host/install.ps1` genera e gestisce in modo idempotente CA locale e certificato server con SAN `IP:<IP del PC>`, esporta solo il certificato pubblico della CA (`%ProgramData%\HomeCanvasPcStats\ca.crt` o `-ExportCaTo`), gestisce conservazione/rinnovo (`-RenewCertificate`) e rotazione (`-RotateCa`), stampa il riepilogo con URL, scadenze, comandi `scp`/`ssh` esatti per il Pi e nota DHCP/IP firewall, ed esegue la verifica post-installazione (`-Verify` o automatica) di servizio, firewall, certificati/CA e `GET /v1/health` via HTTPS con verifica TLS ancorata alla CA locale e al certificato server. `tools/install-panel-ca.sh` installa in modo idempotente il solo certificato pubblico in `/usr/local/share/ca-certificates/`, esegue `update-ca-certificates`, riavvia `homecanvas.service` utente se presente e verifica con `openssl verify`. Verifica reale su PC `SIMONE` e Pi `raspi-canvas` completata con evidenze sanificate in [`docs/fase-3-setup-report.md`](docs/fase-3-setup-report.md).
- **Contratto API** (schema 1, endpoint `GET /v1/health` e `GET /v1/stats`, codici `issues`, casi `null`, TLS e autenticazione): [`docs/api.md`](docs/api.md).
- **Core** (`net10.0`, testabile su Linux): modelli e parser/serializzatore del contratto JSON, logica pura di campionamento e hosting (configurazione, token hash, routing/auth, parser HTTP) in `host/HomeCanvasPcStats.Core/`.
- **Host Windows** (`net10.0-windows`): servizio Windows senza GUI, listener HTTPS/1.1 minimale su `SslStream` (TLS 1.2/1.3, nessun listener HTTP), soli `GET /v1/health` e `GET /v1/stats`, token bearer opzionale con hash salato e rotazione atomica, CLI `--once`, `--version`, `--rotate-token`. Provider Windows per `GetSystemTimes`, DXGI, LibreHardwareMonitorLib (`0.9.6`) e fallback PDH `GPU Engine` (`System.Diagnostics.PerformanceCounter` `10.0.16`).
- **Installer e setup guidato** (`host/install.ps1`, `host/InstallerCertificates.ps1`, `host/InstallerPawnio.ps1`, `host/InstallerVerify.ps1`, `host/uninstall.ps1`, `host/build.ps1`): servizio con account virtuale `NT SERVICE\HomeCanvasPcStats`, ACL minime in `%ProgramData%\HomeCanvasPcStats\`, firewall TCP/porta/programma/profilo Private/IP esatto del pannello, pubblicazione self-contained single-file `win-x64` con Workstation GC e ReadyToRun. CA locale e certificato server (RSA 3072/2048, SHA-256, SAN `IP:<IP ascolto>`, EKU `serverAuth`, CA 3650 giorni, server 397 giorni) generati e gestiti in modo idempotente; `ca.crt` pubblico esportato, `ca.key` in `%ProgramData%` con ACL solo SYSTEM/Administrators (non leggibile dal servizio); `install.json` non segreto per la verifica; `-Verify`, `-RenewCertificate`, `-RotateCa`, `-ExportCaTo`, `-PanelUser`. Se il device PawnIO è presente, `install.ps1` imposta l'ACL del device ristretta a SYSTEM, Administrators e service account (#22); `uninstall.ps1` ripristina la security descriptor predefinita; la guida passo-passo multi-dispositivo è in [`docs/install.md`](docs/install.md) (#25).
- **Limite CPU oltre 64 processori:** `GetSystemTimes` copre solo il processor group chiamante; l'host rileva più processor group attivi e restituisce `cpu.usage: null` con `cpu_usage_unavailable` invece di una percentuale parziale.
- **Temperatura CPU:** letta via LHM. Con PawnIO installato separatamente e l'ACL del device impostata da `install.ps1` (accesso completo solo a SYSTEM, Administrators e service account virtuale), l'account del servizio legge i sensori CPU (`CPU Package`) e `cpu.temp` è numerico senza `cpu_temp_unavailable`. Se PawnIO manca o il device non è accessibile, il servizio continua con privilegi minimi e restituisce `cpu.temp: null` con `cpu_temp_unavailable` (il widget mostra `n/d`). I valori reali dipendono da hardware e driver e vanno verificati sul target.
- **Widget** `dms1e4_pc_stats` (Fase 4, #21, completato; #24 in `docs/fase-4-onboarding-report.md`; layout responsive #46 in `docs/fase-4-layout-responsive-report.md`): add-on in `widgets/dms1e4_pc_stats/` con nome “PC stats”, icona 🖥️, categoria Home lab, permesso `network`, 3×3 predefinito e consigliato, 2×2 minimo e `fitsItself: true`. Opzioni `address` (HTTPS con IPv4 privato e porta esplicita), `name` (con indicazione 3×3/3×2/4×3 e minimo 2×2), `refresh` (2/3/5/10 s, default 2) e `token` (`OptionKind.secret`, vuoto se non richiesto). Usa `httpClient()` di HomeCanvas con timeout 2/4 s e `followRedirects: false`, nessuna richiesta in `build`, polling solo da visibile con fetch immediato alla riapparizione, cache in memoria LRU fino a 16 destinazioni con ultimo dato valido fresco 30 s e dati vecchi attenuati con età. Stati distinti per configurazione mancante/non valida, lettura, dati validi, metrica assente (`n/d`), TLS, host non raggiungibile/timeout, `401`, risposta inattesa, schema non supportato e risposta non valida; un errore conserva l’ultimo dato buono. Layout adattivo per proporzione basato su `constraints` e rapporto d’aspetto: CPU e GPU affiancate nei tile larghi/bassi (es. 4×2, 6×2, 12×2), impilate in quadrati/verticali (3×3, 2×4, 2×6, 2×8); header e metriche compattati nei tile stretti/alto. Tipografia misurata con `TextPainter` e dimensioni minime leggibili (valori principali ≥18 px, testi secondari ≥10,5 px), scala testo limitata a 1,6 nel tile, nessun `FittedBox` sull’intero contenuto; nomi e messaggi lunghi vanno a capo o usano ellissi con tooltip, senza overflow a testo 1,0/1,6/2,0. Verificato nell’`app-ref` fissato che `DashboardWidgetType` non espone limiti massimi o di proporzione (griglia 12×8, width/height limitati 1..12/1..8): nessun limite massimo imponibile senza cambiare HomeCanvas, il layout copre le combinazioni estreme fino a 12×8 senza rompere i tile esistenti. Test con fake host HTTPS (risposta completa, `null`, JSON invalido, schema sconosciuto, timeout, TLS, offline, token valido/errato, recupero, cache e LRU), test di testo ingrandito/overflow, proporzioni estreme 4×2/6×2/12×2/2×4/2×6/2×8/12×8, tutti gli stati e verifica geometrica affiancato/impilato; screenshot ed export single-file rigenerati senza token. Dettagli ed evidenze in [`docs/fase-4-report.md`](docs/fase-4-report.md), [`docs/fase-4-onboarding-report.md`](docs/fase-4-onboarding-report.md) e [`docs/fase-4-layout-responsive-report.md`](docs/fase-4-layout-responsive-report.md). Verifica visiva sul Pi reale completata con esito positivo il 20/12/2026. **Per modificare le dimensioni del tile, oltre a ridimensionarlo trascinandone l'angolo, è consigliato cambiare la dimensione del testo (`Text size`) dalla dashboard web** (editor del tile → pannello Widget → Save to panel), non solo la dimensione del tile; questo punto deve restare chiaro anche nel README rinnovato in #37.
- **Onboarding, messaggi azionabili e Custom widget single-file (#24, completato):** messaggi distinti con azione indicata per indirizzo mancante/non valido (apertura impostazioni del tile ed esempio), lettura iniziale, TLS/CA (`tools/install-panel-ca.sh`), `401`/token (`--rotate-token` o impostazioni), timeout/host irraggiungibile, schema non supportato e risposta non valida, senza cancellare l’ultimo dato valido. `cpu.temp` assente resta `n/d` con nota `cpu_temp_unavailable` e tooltip, senza falso allarme. Testi di aiuto aggiornati per `address`, `name`, `refresh`, `token` (facoltativo, rotazione `--rotate-token`, salvataggio in chiaro di HomeCanvas). Controllo “Verifica connessione” negli stati di errore basato su `GET /v1/health`: solo al tocco, nessuna richiesta in `build`, nessun effetto su polling/cache e nessuna azione da tile nascosto. Variante single-file generata con `python3 tools/export_custom_widget.py` in `exports/dms1e4_pc_stats_custom.dart` (un solo `.dart`, `final widgetType = DashboardWidgetType(...)`, parser incluso, nessun import di file propri), verificata su `app-ref` con l’add-on multi-file canonico; comando di controllo `python3 tools/export_custom_widget.py --check` e test `tools/test_export_custom_widget.py` + test Flutter dedicati. Dettagli ed evidenze in [`docs/fase-4-onboarding-report.md`](docs/fase-4-onboarding-report.md).
- **Guida utente multi-dispositivo (#25, completata il 20/12/2026):** [`docs/install.md`](docs/install.md) accompagna un utente non sviluppatore dall'installazione all'uso del widget in italiano: ruoli di PC Windows, Raspberry Pi via SSH, schermo/touch del pannello e browser di PC o telefono; rete privata e prenotazioni DHCP; verifica del pacchetto/checksum; installazione separata di PawnIO con consenso e comportamento `cpu.temp: n/d`/`cpu_temp_unavailable`; comandi copiaincolla per `host/build.ps1`, `host/install.ps1`, `tools/install-panel-ca.sh` via `scp`/`ssh`, `-Verify` e `curl` da Pi; passaggi HomeCanvas esatti sull'`app-ref` fissato (login con codice sul pannello, interruttore **Settings → Display → Dashboard → “Widgets written in Dart”**, Custom widget single-file per il repository privato e libreria di terze parti `dms1e4/PFMonitor` per #29, aggiunta del tile su pagina di prova e opzioni `Address`, `Name`, `Refresh every`, `Token`); troubleshooting, manutenzione (IP, token, rinnovo/rotazione certificati), disinstallazione/ripristino da pacchetto pulito e sicurezza. La guida è stata usata come copione nella validazione end-to-end di #26, aggiornata con il wizard #39, verificata con il pacchetto privato e finalizzata in #27 ([`docs/package.md`](docs/package.md)); sarà tradotta in #28.
- **Wizard Windows guidato (#39, completato e verificato il 20/12/2026; follow-up #43–#45):** `host/PFMonitor.Setup/` è un'app WinForms `net10.0-windows` self-contained single-file (`PFMonitor.Setup.exe`, elevazione UAC) con logica testabile in `host/PFMonitor.Setup.Core/` (`net10.0`): validazione input/IP/rete Private e porta occupata, preflight azionabile, parser di `install.ps1`/`-Verify`/`uninstall.ps1`/`--rotate-token`/script CA con estrazione del token una sola volta in memoria e redazione da log/riepiloghi, `TokenVault` mascherato con copia, verifica PawnIO (hash SHA-256 `1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032`, versione file `2.2.0.0`, firma Authenticode `namazso.eu`, conferma esplicita prima dell'esecuzione, nessun download/artefatto incluso), comandi `scp`/`ssh` con `ssh -t` e solo `ca.crt` pubblico + `tools/install-panel-ca.sh`, azioni di manutenzione (`-Verify`, `--rotate-token`, `-RenewCertificate`, `-RotateCa`, riavvio device PawnIO/servizio con `pnputil`/`Restart-Service`, `uninstall.ps1` con `-RemoveData` e doppia conferma). Riusa `host/install.ps1`, `host/Installer*.ps1`, `host/uninstall.ps1` e `tools/install-panel-ca.sh` senza duplicare né allentare le regole di sicurezza; la guida `docs/install.md` (sezione 2, inclusa la sezione 2.9 sullo stato del servizio in background) è aggiornata con il percorso wizard e mantiene i comandi manuali come fallback. Pubblicazione con `host/build-wizard.ps1`; test Core (`PFMonitor.Setup.Core.Tests`, 64 casi), test Windows probe/form (`PFMonitor.Setup.Tests`, 7 casi, incluso il controllo anti-troncamento dei suggerimenti token), controlli statici PowerShell e CI aggiornata. Verifica manuale del 20/12/2026 su PC/Pi reali: installazione pulita con nuovo token, CA sul Pi via OpenSSH, widget Custom con temperature CPU/GPU numeriche, prova negativa artefatto PawnIO, `-Verify`, rotazione token, rinnovo certificato, rotazione CA + CA sul Pi, disinstallazione con/senza `-RemoveData`, reinstallazione idempotente e installazione finale pulita; corretto il testo del suggerimento token che risultava troncato. Limite documentato: il test visivo senza PawnIO sul pannello richiede un riavvio del PC (device in attesa di riavvio); lato host `--once` senza ACL restituisce `cpu.temp: null`/`cpu_temp_unavailable`. Dettagli ed evidenze in [`docs/fase-5-wizard-report.md`](docs/fase-5-wizard-report.md). Follow-up aperti sul wizard: #43 download guidato di PawnIO, #44 indicatore tray/stato in background e #45 restyling grafico e UX.
- **Validazione end-to-end (#26, completata il 21/12/2026, PR #50):** percorso pulito su PC e Pi reali con wizard #39 e dashboard HomeCanvas, sia **senza PawnIO** (`cpu.temp` `n/d`/`cpu_temp_unavailable`, altre metriche funzionanti) sia **con PawnIO** (installer ufficiale verificato hash/versione/firma e consenso esplicito, ACL ristretta al service account, temperatura CPU numerica); verificati login con codice, interruttore **Widgets written in Dart** sul pannello, upload del Custom widget single-file (`exports/dms1e4_pc_stats_custom.dart`, build 251 s, hash coincidente), pagina di prova, opzioni Address/Name/Refresh/Token e salvataggio; percorsi manuali di fallback (`install.ps1 -Verify`, `uninstall.ps1 -RemoveData`, `install.ps1` con/senza token, `tools/install-panel-ca.sh` via `scp`/`ssh`); TLS con CA sconosciuta e SAN errato rifiutati, HTTP in chiaro rifiutato, firewall esatto verificato con blocco del telefono LAN, token attivo (401/200) e senza token (200); confronto letture con Task Manager e HWiNFO portable; layout 3×3, 6×2, 2×6, Text size 1,4, messaggio indirizzo non valido senza overflow; widget nascosto senza richieste (0 nuove connessioni in 30 s) e ripresa al ritorno (5 connessioni/10 s); recupero automatico di servizio e widget dopo i riavvii. **Limiti documentati e accettati dall'utente il 21/12/2026:** sleep/wake e prova di durata 12–24 h non conclusi in modo pulito per instabilità hardware/firmware del PC di prova (errori PCI Express `WHEA-Logger 16/17`, riavvii anomali; utente indica BIOS/driver Intel ME da aggiornare e crash analoghi già avvenuti); budget memoria oltre i limiti in una rilevazione dopo 3 h 44 min (working set 81.530.880 byte, private 30.859.264 byte) tracciato nel follow-up **#49**. Guida aggiornata con nota sulla finestra OpenSSH (`Premere INVIO`), etichette italiane e comportamento layout 3×3 su pannello 800×480; dettagli ed evidenze sanificate in [`docs/fase-5-e2e-report.md`](docs/fase-5-e2e-report.md).
- **Pacchetto privato (#27, completato):** `python3 tools/build_package.py --out dist` assembla `PFMonitor-0.1.0-private.zip` (e `.sha256`) da soli file tracciati da git, host/wizard pubblicati, ZIP self-contained `host/artifacts/packages/HomeCanvasPcStats-0.1.0-win-x64.zip`, `VERSION`, `SHA256SUMS.txt`, `THIRD-PARTY-NOTICES.md`, `licenses/` e documentazione; rifiuta PawnIO, token/configurazioni, chiavi private, certificati, `bin/obj`, `*.pdb` e CR in `install-panel-ca.sh`. `tools/verify-package.ps1` verifica una cartella estratta (versione host `0.1.0`, file wizard `0.1.0.0`, hash, assenza segreti/PawnIO, host ZIP). Dettagli in [`docs/package.md`](docs/package.md); evidenze in [`docs/fase-6-package-report.md`](docs/fase-6-package-report.md). Il checksum rileva corruzioni ma non sostituisce la fiducia nella provenienza; **non esiste aggiornamento automatico**. Il repository resta privato e nessuna release/PR al catalogo è stata pubblicata.
- **Fake host HTTPS**: `tools/fake_host.py` (solo libreria standard Python) per sviluppo e test del contratto e del widget.
- **Libreria HomeCanvas**: `tools/`, `templates/`, `app-ref`, `.flutter-version` derivati da [HomeCanvas-Widgets](https://github.com/vwillcox/HomeCanvas-Widgets) e fissati a versioni esatte.

### Versioni fissate

- `app-ref`: `9e3b4403e61d722f379c78db761808f8e75b4a03` (HomeCanvas `main` al 17/12/2026, versione 2.1.1+14)
- `.flutter-version`: `3.47.7` (Dart 3.13.5)

### Esito Fase 0 (18/12/2026)

Gate superato con la riserva tracciata nella issue #22, poi chiusa il 19/12/2026 con l'ACL del device PawnIO ristretta all'account del servizio: TLS, firewall e metriche GPU/CPU usage verificate su PC e Pi reali; evidenze in [`docs/fase-0-report.md`](docs/fase-0-report.md) e [`docs/fase-3-pawnio-acl-report.md`](docs/fase-3-pawnio-acl-report.md).

### Esito Fase 3 — base host (19/12/2026, #20)

Verificati su PC e Pi reali: account virtuale non amministratore `NT SERVICE\HomeCanvasPcStats`, ACL minime, firewall ristretto con blocco di un secondo host LAN (telefono in timeout), TLS 1.2/1.3 con rifiuto di CA sconosciuta e SAN errato, API `401/200/404/405`, rotazione token immediata senza riavvio, assenza di token in file/log/Event Log, reinstall e uninstall idempotenti e selettivi. PawnIO e HVCI non sono stati modificati. Risorse del servizio: working set 61,85 MB a riposo e 65,90 MB in polling, private bytes 17,47–19,39 MB, CPU 0,191% della capacità totale in polling e 0% a riposo (budget rivisto approvato dall'utente). Dettagli ed evidenze in [`docs/fase-3-report.md`](docs/fase-3-report.md).

### Esito Fase 4 — widget HomeCanvas (19/12/2026, #21)

Widget `dms1e4_pc_stats` completo e verificato automaticamente contro l’`app-ref` fissato (`9e3b4403e61d722f379c78db761808f8e75b4a03`, HomeCanvas 2.1.1+14): `flutter analyze` senza problemi, 62 test superati (inclusi fake host HTTPS con certificati temporanei, TLS, timeout, offline, token valido/errato, recupero, cache LRU e layout 2×2/3×2/4×3 con testo ingrandito), controlli `catalogue.py check`/`--app` senza errori e screenshot 960×600 rigenerato dai soli `preview`. Evidenze sanificate in [`docs/fase-4-report.md`](docs/fase-4-report.md).

### Esito Fase 4 — onboarding, messaggi azionabili e Custom widget single-file (19/12/2026, #24)

Messaggi azionabili e distinti, nota `cpu_temp_unavailable`/`n/d`, testi di aiuto delle opzioni e controllo di connessione manuale su `/v1/health` verificati con test Flutter dedicati (74 test superati, 2 saltati) e fake host HTTPS. Variante single-file `exports/dms1e4_pc_stats_custom.dart` (59.740 byte) generata e verificata con `python3 tools/export_custom_widget.py --check`, `python3 tools/test_export_custom_widget.py` (7 test) e compilazione come `customCodeWidgets` su HomeCanvas all’`app-ref` fissato, mantenendo l’add-on multi-file come sorgente canonico. Screenshot rigenerato invariato (960×600, 29.506 byte) senza token. Evidenze sanificate in [`docs/fase-4-onboarding-report.md`](docs/fase-4-onboarding-report.md). La verifica end-to-end sul Pi e l’upload reale dalla pagina Custom widgets restano nella issue #26.

### Esito Fase 4 — layout responsive del widget (20/12/2026, #46, chiusa)

Layout rifatto in `widgets/dms1e4_pc_stats/dms1e4_pc_stats.dart` con breakpoint su `constraints`/rapporto d’aspetto: CPU e GPU affiancate nei tile larghi e bassi, impilate in quadrati/verticali, header/footer/metriche adattivi e tipografia misurata con `TextPainter` (minimi leggibili, scala testo limitata a 1,6 nel tile), nessun `FittedBox` sull’intero contenuto. Verificato sull’`app-ref` fissato che `DashboardWidgetType` non supporta `maxWidth`/`maxHeight`/proporzione (griglia 12×8): nessun limite massimo aggiunto; restano default 3×3, minimo 2×2 e `fitsItself: true`. Aggiunti test per proporzioni estreme 4×2/6×2/12×2/2×4/2×6/2×8/12×8, scala testo 1,0/1,6/2,0, nomi lunghi, tutti gli stati, assenza di overflow e disposizione affiancata/impilata; rigenerati export single-file `exports/dms1e4_pc_stats_custom.dart` e screenshot; guida `docs/install.md` e testi del widget aggiornati con dimensioni consigliate e limiti. Verifica visiva sul Raspberry Pi reale completata con esito positivo (confermata dall’utente il 20/12/2026); PR #48 con CI verde. Per regolare le dimensioni, oltre al ridimensionamento del tile, è consigliato modificare **Text size** dalla dashboard web (editor del tile → pannello Widget → Save to panel), sempre dalla dashboard web. Evidenze sanificate in [`docs/fase-4-layout-responsive-report.md`](docs/fase-4-layout-responsive-report.md).

### Esito Fase 5 — validazione end-to-end (20–21/12/2026, #26, chiusa)

Validazione completa su PC e Pi reali con il wizard #39 e la dashboard HomeCanvas: percorso pulito senza PawnIO (`n/d`/`cpu_temp_unavailable`) e con PawnIO (verifica hash/versione/firma `namazso.eu`, consenso esplicito, ACL ristretta, temperatura CPU numerica), CA pubblica sul Pi via OpenSSH, login con codice e interruttore **Widgets written in Dart** sul pannello, upload del Custom widget single-file su pagina di prova, configurazione tile e salvataggio, fallback manuali (`-Verify`, `install-panel-ca.sh`, `uninstall.ps1 -RemoveData`, `install.ps1` con/senza token), TLS/firewall/token (401/200 con e senza token, blocco telefono LAN), confronto con Task Manager e HWiNFO, layout 3×3/6×2/2×6 e Text size 1,4 senza overflow, nessuna richiesta a widget nascosto, recupero dopo riavvio. Evidenze sanificate in [`docs/fase-5-e2e-report.md`](docs/fase-5-e2e-report.md); limiti ambientali accettati dall’utente (sleep/wake e durata 12–24 h non conclusi per instabilità hardware PCIe/riavvii del PC di prova; budget memoria oltre i limiti dopo ~3 h 44 min) con follow-up **#49**.

## Struttura

```text
host/
  HomeCanvasPcStats.Core/       # net10.0: contratto JSON, campionamento puro, config/token/API
  HomeCanvasPcStats/            # net10.0-windows: provider Windows, servizio, HTTPS, CLI
  HomeCanvasPcStats.Tests/      # test Core (net10.0, girano anche su Linux)
  HomeCanvasPcStats.Host.Tests/ # test host Windows (TLS, API, certificato, CLI)
  HomeCanvasPcStats.slnx
  PFMonitor.Setup.Core/         # net10.0: validazione, preflight rete, parser output, token vault, comandi, politica PawnIO (#39)
  PFMonitor.Setup/              # net10.0-windows: wizard WinForms guidato UAC PFMonitor.Setup.exe (#39)
  PFMonitor.Setup.Core.Tests/   # test Core del wizard (net10.0, girano anche su Linux)
  PFMonitor.Setup.Tests/        # test Windows probe/form del wizard (net10.0-windows)
  InstallerCommon.ps1           # funzioni PowerShell testabili (ACL, firewall, token, scrittura atomica)
  InstallerCertificates.ps1     # CA/certificato server, piano idempotente, export CA, riepilogo
  InstallerPawnio.ps1           # ACL device PawnIO ristretta al service account e ripristino (#22)
  InstallerVerify.ps1           # verifica servizio, firewall, ACL PawnIO, certificati e /v1/health TLS
  install.ps1                   # servizio, certificato/CA, firewall, token, riepilogo, -Verify
  uninstall.ps1                 # rimozione servizio e regola propria
  build.ps1                     # publish self-contained single-file host win-x64
  build-wizard.ps1              # publish self-contained single-file wizard win-x64 (#39)
  tests/                        # test delle funzioni PowerShell
widgets/dms1e4_pc_stats/        # add-on HomeCanvas completo + parser + test
exports/dms1e4_pc_stats_custom.dart # export single-file generato per Custom widgets
tools/                          # catalogue.py e strumenti della libreria + fake_host.py
tools/export_custom_widget.py   # genera/verifica l'export single-file (#24)
tools/test_export_custom_widget.py # test dell'export Custom widget (#24)
tools/install-panel-ca.sh       # installazione idempotente CA pubblica sul Pi via SSH
tools/test_install_panel_ca.sh  # test automatico dello script Pi (CI Linux)
templates/                      # template add-on (dart, json)
docs/api.md                     # contratto API
docs/install.md                 # guida utente passo-passo multi-dispositivo (#25 + wizard #39, finalizzata in #27)
docs/package.md                 # pacchetto privato 0.1.0: contenuto, creazione, verifica, installazione/ripristino (#27)
docs/fase-0-report.md           # evidenze Fase 0
docs/fase-3-report.md           # evidenze verifica reale Fase 3 (#20)
docs/fase-3-setup-report.md     # evidenze verifica reale setup guidato (#23)
docs/fase-3-pawnio-acl-report.md # evidenze verifica reale ACL PawnIO e temperatura CPU (#22)
docs/fase-4-report.md           # evidenze Fase 4: widget, cache, stati e fake host (#21)
docs/fase-4-onboarding-report.md # evidenze onboarding, messaggi azionabili e Custom widget (#24)
docs/fase-4-layout-responsive-report.md # evidenze layout responsive, limiti HomeCanvas e test (#46)
docs/fase-5-wizard-report.md    # evidenze implementazione, test e verifica manuale wizard Windows guidato (#39)
docs/fase-5-e2e-report.md       # evidenze validazione end-to-end wizard + HomeCanvas + rete reale (#26)
docs/fase-6-package-report.md   # evidenze documentazione finale e pacchetto privato (#27)
VERSION                         # 0.1.0, versione host/wizard/pacchetto
THIRD-PARTY-NOTICES.md          # avvisi/licenze di terze parti e riferimenti PawnIO (non incluso)
licenses/                       # testi completi delle licenze di terze parti
tools/build_package.py          # creazione e verifica del pacchetto privato (#27)
tools/verify-package.ps1        # verifica del pacchetto estratto: versione, SHA-256, file, niente segreti/PawnIO
tools/test_build_package.py     # test automatici del pacchetto (#27)
.github/workflows/check.yml     # CI: safety/tools, widget, Core, host, wizard, pacchetto, publish indice
app-ref                         # commit HomeCanvas usato per widget e test
.flutter-version                # versione Flutter fissata
```

## Dati e sicurezza dell'host

- Directory dati: `%ProgramData%\HomeCanvasPcStats\` con ACL protetta (amministratori/SYSTEM controllo completo, `NT SERVICE\HomeCanvasPcStats` sola lettura). Contiene `config.json`, `ca.crt` (solo certificato pubblico della CA), `ca.key` (chiave privata CA, ACL solo SYSTEM/Administrators: il servizio non la legge), `server.crt`, `server.key`, `install.json` (metadati non segreti: IP/porta/IP pannello/utente, percorso CA esportato, scadenze; usato da `-Verify`), l'eventuale `token.json` (solo sale e hash salato, mai il token in chiaro) e la sottocartella `bundle` scrivibile dal solo servizio per l'estrazione single-file.
- `config.json`: `listenAddress` (IPv4 privato esatto), `port` (default `8765`), `tokenRequired` booleano. Se `tokenRequired` è `true`, la mancanza o il danneggiamento di `token.json` fanno fallire l'avvio o rispondere `500` (fail-closed), mai disabilitare l'autenticazione.
- Il listener accetta solo TLS 1.2/1.3, una richiesta per connessione (`Connection: close`), header entro 8 KiB e al massimo 16 connessioni; non esiste alcun listener o fallback HTTP. Il certificato server deve essere PEM con chiave privata, SAN `IP:<IP ascolto>`, EKU `serverAuth` e chiave RSA ≥2048 o ECDSA ≥256; viene validato all'avvio.
- Il token è opzionale (difesa aggiuntiva): 32 byte casuali base64url, hash `SHA-256(salt || token)` con confronto a tempo costante. `--rotate-token` richiede privilegi amministrativi, aggiorna `token.json` atomicamente e mostra il nuovo token una sola volta; il servizio lo rilegge a ogni richiesta, quindi il token precedente smette subito di funzionare senza riavvio. Se il token non è configurato, `--rotate-token` non lo abilita: usare `install.ps1 -GenerateToken`.
- `install.ps1` richiede elevazione, `-PanelIp` e, se il PC ha più indirizzi privati attivi, `-ListenAddress`; la rete deve essere impostata come Privata. Senza `-CertificatePath`/`-PrivateKeyPath` (modalità consigliata) genera e conserva in modo idempotente CA locale (3650 giorni) e certificato server (397 giorni, SAN `IP:<ListenAddress>`): se validi e non in scadenza li lascia invariati byte per byte; rinnova il server con la stessa CA se `-RenewCertificate`, se il SAN/IP cambia o se scade entro 30 giorni; ruota CA e server se `-RotateCa`, se la CA scade entro 90 giorni o non è valida; sostituisce i file atomicamente senza duplicati. Esporta il solo pubblico `ca.crt` in `%ProgramData%\HomeCanvasPcStats\ca.crt` oppure in `-ExportCaTo`; non esporta mai `ca.key`/`server.key`. `-PanelUser` (default `pi`) compare nei comandi `scp`/`ssh` stampati nel riepilogo. `-CertificatePath`/`-PrivateKeyPath` restano supportati come modalità esplicita avanzata (nessuna CA locale generata/esportata). Non scarica né installa PawnIO: se il device `ROOT\PAWNIO\0000` è presente, imposta in modo idempotente la sua security descriptor con l'SDDL minimale `D:P(A;;GA;;;SY)(A;;GA;;;BA)(A;;GA;;;<SID-service-account>)` (accesso completo solo a SYSTEM, Administrators e `NT SERVICE\HomeCanvasPcStats`); se il device manca avvisa e lascia `cpu.temp: null` con `cpu_temp_unavailable` finché PawnIO non viene installato separatamente e `install.ps1` non viene rieseguito. La modifica all'ACL del device è una deroga esplicita e limitata: il servizio resta non amministratore, ma il suo account ottiene accesso kernel-level a PawnIO; nessuna ACE è concessa a utenti interattivi, `Users`, `Everyone`, `Authenticated Users` o `INTERACTIVE`, e HVCI/blocklist driver restano attivi. Per rendere effettiva la modifica può essere necessario riavviare il PC (o reinstallare il device); l'installer lo ricorda. In alternativa verificata sul target, da PowerShell amministratore: `pnputil /restart-device "ROOT\PAWNIO\0000"` e `Restart-Service HomeCanvasPcStats`. Senza `-GenerateToken` il token esistente viene conservato; con `-GenerateToken` viene sostituito e mostrato una sola volta. Il riepilogo non contiene mai il token, chiavi private o certificati privati; al termine l'installer esegue la verifica post-installazione e fallisce con messaggi azionabili se servizio, firewall, ACL PawnIO (se presente), certificati o `/v1/health` non sono corretti.
- `install.ps1 -Verify [-PanelIp <IP pannello>]` esegue solo la verifica: servizio `HomeCanvasPcStats` in esecuzione con account/percorso attesi; regola firewall `HomeCanvasPcStats HTTPS` con TCP/porta/programma/profilo Private/IP locale/IP esatto del pannello (se l'IP del Pi è cambiato indica come aggiornarla); ACL del device PawnIO conforme (`[OK]`), device assente (`[WARN]`, `cpu.temp` resta `n/d`) o ACL non conforme (`[FAIL]` con comando azionabile); validità di CA/server/chiave e corrispondenza del `ca.crt` esportato; `GET /v1/health` via HTTPS con verifica TLS ancorata alla CA locale e al certificato server installato, senza callback che ignorino errori. Con il token generato nella stessa esecuzione verifica `200` con Bearer; se il token non è disponibile (reinstallazione o `-Verify` successivo) verifica `401` con `WWW-Authenticate: Bearer` e token assente/errato viene rifiutato se fornito. Nessun token viene stampato o salvato.
- `tools/install-panel-ca.sh [ca.crt]` (default `/tmp/pfmonitor-ca.crt`) va eseguito sul Pi tramite i comandi `scp`/`ssh` del riepilogo: rifiuta file con chiavi private o non CA, installa solo il certificato pubblico in `/usr/local/share/ca-certificates/pfmonitor-host-ca.crt` (root:root 0644) in modo atomico, esegue `update-ca-certificates`, verifica con `openssl verify` contro il bundle di sistema, riavvia `homecanvas.service` utente se presente/attivo e stampa un esito chiaro. È idempotente e non richiede né salva chiavi private.
- `uninstall.ps1` rimuove solo il servizio e la regola firewall `HomeCanvasPcStats HTTPS` e ripristina la security descriptor predefinita del device PawnIO (`D:P(A;;GA;;;SY)(A;;GA;;;BA)`) rimuovendo l'ACE del service account; senza `-RemoveData` lascia i dati in `%ProgramData%`. Non disinstalla PawnIO e non tocca altre regole o servizi estranei.

## Verifiche locali

Requisiti: .NET SDK 10, Python 3, OpenSSL (per i certificati di test del fake host), Git Bash (per gli script della libreria), Flutter 3.47.7 (per i test del widget).

```bash
# Controlli add-on e strumenti (su Windows con locale non UTF-8: PYTHONUTF8=1)
python3 tools/test_catalogue.py
python3 tools/test_fake_host.py
python3 tools/export_custom_widget.py --check
python3 tools/test_export_custom_widget.py
python3 tools/catalogue.py check

# Host
dotnet test host/HomeCanvasPcStats.Tests/HomeCanvasPcStats.Tests.csproj -c Release
dotnet build host/HomeCanvasPcStats/HomeCanvasPcStats.csproj -c Release
dotnet test host/HomeCanvasPcStats.Host.Tests/HomeCanvasPcStats.Host.Tests.csproj -c Release

# Wizard Windows guidato (#39): logica testabile su Linux/Windows e test Windows probe/form
dotnet test host/PFMonitor.Setup.Core.Tests/PFMonitor.Setup.Core.Tests.csproj -c Release
dotnet build host/PFMonitor.Setup/PFMonitor.Setup.csproj -c Release
dotnet test host/PFMonitor.Setup.Tests/PFMonitor.Setup.Tests.csproj -c Release

# CLI senza privilegi amministrativi (dopo la pubblicazione)
.\host\artifacts\publish\win-x64\HomeCanvasPcStats.exe --version
.\host\artifacts\publish\win-x64\HomeCanvasPcStats.exe --once

# Installer: funzioni PowerShell, certificati/riepilogo/verifica e pubblicazione single-file (Windows PowerShell)
powershell -NoProfile -ExecutionPolicy Bypass -File host/tests/installer-scripts.tests.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File host/build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File host/build-wizard.ps1

# Script CA del Pi: test Linux idempotente e rifiuto chiavi private/non CA (CI Ubuntu)
bash tools/test_install_panel_ca.sh

# Widget dentro HomeCanvas (stesse operazioni della CI)
bash tools/try.sh

# Export single-file per la pagina Custom widgets (rigenerare dopo modifiche al widget)
python3 tools/export_custom_widget.py
python3 tools/export_custom_widget.py --check

# Pacchetto privato (#27): test, creazione e verifica (dopo host/build.ps1 e host/build-wizard.ps1)
python3 tools/test_build_package.py
python3 tools/build_package.py --out dist
python3 tools/build_package.py --verify dist/PFMonitor-0.1.0-private.zip
# Dopo l'estrazione in una cartella pulita:
# powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\verify-package.ps1
```

In CI, dopo `generate`, l’export `exports/dms1e4_pc_stats_custom.dart` viene copiato in `HOMECANVAS_WIDGETS` prima di `scripts/widget-build.sh generate` così entra come `customCodeWidgets` e viene analizzato/compilato sull’`app-ref` fissato. In locale si può fare lo stesso impostando `HOMECANVAS_WIDGETS` a una cartella che contiene l’export. Dettagli ed evidenze in [`docs/fase-4-onboarding-report.md`](docs/fase-4-onboarding-report.md).

### Pacchetto privato (#27)

Il pacchetto privato `PFMonitor-0.1.0-private.zip` (più `PFMonitor-0.1.0-private.zip.sha256`) si crea su Windows dopo aver pubblicato host e wizard e contiene:

- sorgenti tracciati da git, documentazione, widget e `exports/dms1e4_pc_stats_custom.dart`;
- `host\artifacts\publish\win-x64\HomeCanvasPcStats.exe` (self-contained single-file `win-x64`, versione `0.1.0`);
- `host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe` (wizard #39 self-contained single-file, versione file `0.1.0.0`);
- `host\artifacts\packages\HomeCanvasPcStats-0.1.0-win-x64.zip` (ZIP self-contained dell'host con il solo `HomeCanvasPcStats.exe`);
- `VERSION`, `SHA256SUMS.txt` (tutti i file del pacchetto), `THIRD-PARTY-NOTICES.md`, `licenses/` (MPL-2.0, MIT, HidSharp/Apache-2.0, Mono, HomeCanvas-Widgets) e `docs/package.md` con installazione/ripristino.

Non include PawnIO, token, configurazioni, chiavi private o certificati. Per creare e verificare:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File host\build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File host\build-wizard.ps1
python3 tools\build_package.py --out dist
# Verifica di un archivio o di una cartella estratta:
python3 tools\build_package.py --verify dist\PFMonitor-0.1.0-private.zip
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\verify-package.ps1 -PackageRoot C:\PFMonitor\PFMonitor-0.1.0
```

Lo script rifiuta file vietati (PawnIO, `ca.key`/`server.key`/`server.crt`/`ca.crt`, `token.json`, `config.json`, `install.json`, `*.pfx`/`*.p12`/`*.pdb`, `bin/obj`, `.git`), chiavi/certificati PEM incorporati e CR in `install-panel-ca.sh`; la creazione è deterministica sugli stessi input. Il **checksum rileva corruzioni/modifiche rispetto al valore atteso ma non sostituisce la fiducia nella provenienza**; host e wizard non sono firmati Authenticode dal progetto. **Non esiste aggiornamento automatico:** ogni nuova versione va fornita come nuovo pacchetto verificato. Dettagli completi in [`docs/package.md`](docs/package.md) ed evidenze in [`docs/fase-6-package-report.md`](docs/fase-6-package-report.md).

### Percorso consigliato: wizard Windows guidato (#39)

```powershell
# 1) Pubblicare host e wizard (o usare gli eseguibili già presenti nel pacchetto privato)
powershell -NoProfile -ExecutionPolicy Bypass -File host\build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File host\build-wizard.ps1

# 2) Avviare il wizard con doppio clic (chiede UAC) dalla cartella del pacchetto:
#    host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe
#    In alternativa: PFMonitor.Setup.exe --root C:\PFMonitor\PFMonitor-0.1.0
```

Il wizard guida in italiano: prerequisiti e hash dell'host, scelta degli IP/porta/utente SSH con preflight su rete `Private` e porta occupata, scelta esplicita PawnIO (**Installa PawnIO (per la temperatura CPU)** dopo verifica hash SHA-256/versione/firma Authenticode e conferma, oppure **Continua senza PawnIO** con `cpu.temp: n/d`), esecuzione di `host\install.ps1` con verifica, token mostrato **una sola volta mascherato con copia** (mai in log/file/riepiloghi), installazione della CA pubblica sul Pi tramite finestra OpenSSH (`ssh -t`, password digitate dall'utente e non salvate; solo `ca.crt` pubblico + `tools\install-panel-ca.sh`), verifica finale e passi HomeCanvas, manutenzione (`-Verify`, `--rotate-token`, `-RenewCertificate`, `-RotateCa`, riavvio device PawnIO/servizio, `uninstall.ps1` anche con `-RemoveData` e conferma esplicita). Il wizard non scarica nulla, non include PawnIO, non modifica HVCI/blocklist driver e non allenta TLS/firewall/ACL. Guida passo-passo aggiornata in [`docs/install.md`](docs/install.md) (sezione 2); evidenze e stato test in [`docs/fase-5-wizard-report.md`](docs/fase-5-wizard-report.md).

### Percorso manuale: installazione guidata su PC Windows e Pi (issue #23, fallback/automazione)

I comandi seguenti restano il riferimento sottostante e il fallback per troubleshooting/automazione (stessi script usati dal wizard).

```powershell
# 1) Pubblicare l'host (produce host\artifacts\publish\win-x64\HomeCanvasPcStats.exe)
powershell -NoProfile -ExecutionPolicy Bypass -File host\build.ps1

# 2) Installare/aggiornare da PowerShell amministratore.
#    Genera CA locale e certificato server con SAN IP del PC, esporta ca.crt,
#    crea servizio, firewall ristretto e (se richiesto) token; verifica tutto.
#    Il comando stampa il token una sola volta e il riepilogo con URL, percorso
#    CA e comandi scp/ssh per il Pi.
.\host\install.ps1 -PanelIp 192.168.1.221 -ListenAddress 192.168.1.213 -PanelUser pi -GenerateToken

# 3) Eseguire i comandi scp/ssh stampati nel riepilogo (da un altro computer),
#    ad esempio con CA predefinita C:\ProgramData\HomeCanvasPcStats\ca.crt:
scp "C:\ProgramData\HomeCanvasPcStats\ca.crt" pi@192.168.1.221:/tmp/pfmonitor-ca.crt
scp "C:\PFMonitor\tools\install-panel-ca.sh" pi@192.168.1.221:/tmp/install-panel-ca.sh
ssh pi@192.168.1.221 "chmod +x /tmp/install-panel-ca.sh && /tmp/install-panel-ca.sh /tmp/pfmonitor-ca.crt"

# 4) Verifica successiva senza modifiche (servizio, firewall, certificati/CA e /v1/health)
.\host\install.ps1 -Verify -PanelIp 192.168.1.221

# Esportare il solo certificato pubblico CA in un percorso leggibile dall'utente
.\host\install.ps1 -PanelIp 192.168.1.221 -ListenAddress 192.168.1.213 -ExportCaTo C:\Users\tuoutente\Desktop\pfmonitor-ca.crt

# Rinnovo certificato server con la stessa CA (nessuna azione sul Pi)
.\host\install.ps1 -PanelIp 192.168.1.221 -ListenAddress 192.168.1.213 -RenewCertificate

# Rotazione CA + certificato server (poi rieseguire i comandi scp/ssh sul Pi)
.\host\install.ps1 -PanelIp 192.168.1.221 -ListenAddress 192.168.1.213 -RotateCa

# Se l'IP del Pi cambia: aggiornare la regola firewall senza ruotare i certificati
.\host\install.ps1 -PanelIp 192.168.1.222 -ListenAddress 192.168.1.213

# Rotazione token (PowerShell amministratore; mostra il nuovo token una sola volta)
& 'C:\Program Files\HomeCanvasPcStats\HomeCanvasPcStats.exe' --rotate-token

# Rimozione (senza -RemoveData conserva i dati in ProgramData)
.\host\uninstall.ps1
```

- L'IP del pannello deve restare stabile con prenotazione DHCP: la regola firewall accetta solo quell'IP esatto. Se cambia, rieseguire l'installer con il nuovo `-PanelIp` (i certificati validi vengono conservati e il riepilogo indica il comando esatto).
- Scadenze predefinite: CA locale 3650 giorni, certificato server 397 giorni. L'installer rinnova automaticamente il solo server se scade entro 30 giorni o se cambia l'IP/SAN del PC; ruota CA e server se la CA scade entro 90 giorni o con `-RotateCa`. Dopo una rotazione CA vanno rieseguiti i comandi `scp`/`ssh` sul Pi (lo script del Pi sostituisce il certificato pubblico e riavvia HomeCanvas).
- `C:\ProgramData\HomeCanvasPcStats\ca.key` (chiave privata CA) ha ACL solo SYSTEM/Administrators e non è usata dal servizio; non copiarla sul Pi né committarla. Il solo `ca.crt` pubblico va trasferito con `scp`.
- La modalità con certificato esterno (`-CertificatePath`/`-PrivateKeyPath`) resta supportata per usi avanzati, ma non genera/esporta una CA locale né guida la fiducia del Pi.
- La verifica reale sul PC/Pi è completata (evidenze sanificate in [`docs/fase-3-setup-report.md`](docs/fase-3-setup-report.md)); la guida utente passo-passo multi-dispositivo aggiornata con il wizard è in [`docs/install.md`](docs/install.md) (#25 + #39, usata come copione in #26). Il percorso wizard è stato verificato il 20/12/2026 su PC/Pi reali (evidenze in [`docs/fase-5-wizard-report.md`](docs/fase-5-wizard-report.md)); la validazione end-to-end completa, incluso il test visivo senza PawnIO sul pannello, è stata eseguita il 20–21/12/2026 in #26 (evidenze in [`docs/fase-5-e2e-report.md`](docs/fase-5-e2e-report.md); limiti ambientali su sleep/wake, durata e budget memoria tracciati nel follow-up #49). L'ACL del device PawnIO per la temperatura CPU è gestita da `install.ps1`/`uninstall.ps1` e dal wizard (issue #22, evidenze in [`docs/fase-3-pawnio-acl-report.md`](docs/fase-3-pawnio-acl-report.md) e [`docs/fase-5-wizard-report.md`](docs/fase-5-wizard-report.md)).

### Fake host HTTPS

```bash
# Genera CA/certificato temporanei (OpenSSL) e stampa il percorso della CA
python3 tools/fake_host.py --port 0 --scenario cpu-missing

# Con certificati e token espliciti
python3 tools/fake_host.py --cert server.crt --key server.key --token my-token

# Solo il corpo /v1/stats di uno scenario
python3 tools/fake_host.py --scenario ok --once
```

Dettagli e scenari in [`docs/api.md`](docs/api.md#7-fake-host-https-toolsfake_hostpy).

## Sicurezza

- Solo HTTPS con verifica TLS standard; niente fallback HTTP, nessun bypass dei certificati, nessun redirect seguito.
- Il token del widget è opzionale, non va mai inserito in URL, log, screenshot o repository; HomeCanvas lo salva in chiaro nella propria configurazione. Non committare chiavi private, `token.json` o certificati privati.
- `--rotate-token` e l'installer non scrivono il token in file di riepilogo o log; gli errori del servizio sono generici e non includono header, token o chiavi.
- PawnIO resta un driver installato separatamente con consenso esplicito e verifica dell'artefatto; l'installer non lo scarica né lo installa e non disabilita HVCI o la blocklist driver. La deroga ACL (#22) concede l'accesso al solo device PawnIO al service account virtuale non amministratore (oltre a SYSTEM/Administrators), non a utenti interattivi; `uninstall.ps1` ripristina la security descriptor predefinita.
- **Wizard Windows (#39):** `PFMonitor.Setup.exe` richiede elevazione UAC ma riusa gli stessi script senza duplicare logica di sicurezza: non scarica né include PawnIO, verifica hash SHA-256/versione/firma Authenticode e chiede conferma prima di eseguire l'installer scelto dall'utente; non modifica HVCI/blocklist; il token resta solo in memoria, mascherato con copia, mai in log/file/riepiloghi; le password SSH/sudo sono digitate nella finestra OpenSSH e non salvate; viene trasferito solo `ca.crt` pubblico con `tools/install-panel-ca.sh` (mai `ca.key`/`server.key`/`server.crt`). Il file temporaneo di aiuto contiene solo percorsi/IP/utente pubblici e viene eliminato. Follow-up: #43 download guidato di PawnIO dal repository ufficiale solo dopo consenso esplicito e con verifica obbligatoria hash/versione/firma; #44 indicatore di stato/icona tray del servizio in background (attualmente il servizio non mostra icona nell'area di notifica: stato verificabile da Servizi Windows, `Get-Service HomeCanvasPcStats` o wizard, `docs/install.md` sezione 2.9); #45 restyling grafico e UX del wizard Windows.
- **Pacchetto privato (#27):** `PFMonitor-0.1.0-private.zip` contiene solo file tracciati e artefatti verificati; non include PawnIO, token, configurazioni, chiavi private o certificati. Lo SHA-256 dell'archivio e `SHA256SUMS.txt` vanno verificati con `tools/verify-package.ps1` / `tools/build_package.py --verify`. Il checksum rileva corruzioni ma non sostituisce la fiducia nella provenienza (host e wizard non sono firmati Authenticode); non esiste aggiornamento automatico.
- Il repository resta privato durante l'implementazione; nessuna release pubblica e nessuna PR al catalogo HomeCanvas senza approvazione esplicita dell'utente.
