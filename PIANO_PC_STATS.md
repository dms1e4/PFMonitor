# Piano definitivo — Widget HomeCanvas “PC stats”

**Revisione:** 17/12/2026 — revisione delle obiezioni  
**Aggiornamento 18/12/2026:** Fase 0 completata con esito **GO con riserva** tracciata nella issue #22: la temperatura CPU non è leggibile con i privilegi minimi usando l'ACL predefinita del device PawnIO; l'utente ha deciso di lasciarla temporaneamente `null` e di implementarla successivamente tramite ACL del device ristretta al solo account del servizio (opzione B). Evidenze in `docs/fase-0-report.md`.
**Aggiornamento 19/12/2026:** definiti il percorso utente multi-dispositivo, il setup guidato e l'ordine delle issue con le relative dipendenze. Le issue attive sono numerate in ordine crescente da #20 a #29 secondo l'ordine di esecuzione; le precedenti issue attive (#4, #5, #6, #7, #9, #12, #15, #16, #17, #18) sono chiuse come sostituite e rimandano alle nuove. La verifica dell'installazione dalla libreria di terze parti è rinviata a #29 dopo approvazione esplicita e pubblicazione, perché il repository resta privato fino ad allora e HomeCanvas legge `raw.githubusercontent.com` senza autenticazione.
**Aggiornamento 19/12/2026 (Fase 3, #20):** base di servizio Windows, API HTTPS, token, installer/uninstaller e firewall completata e verificata sul PC e sul Pi reali; evidenze sanificate in `docs/fase-3-report.md`. Il budget risorse è stato **rivisto con approvazione esplicita dell'utente** (working set ≤ 80 MB, private bytes ≤ 25 MB, CPU media < 0,5% al polling ogni 2 s e ≈ 0 a riposo). #20 è chiusa; restavano aperte #21–#29, con #22 (temperatura CPU/ACL PawnIO) e #23 (setup guidato CA/Pi e `-Verify`) immediatamente successive.
**Aggiornamento 19/12/2026 (Fase 4, #21):** widget HomeCanvas `dms1e4_pc_stats` completato: indirizzo HTTPS privato con porta, client HomeCanvas 2/4 s senza redirect, polling solo da visibile con fetch immediato alla riapparizione, cache LRU in memoria a 16 destinazioni con ultimo dato valido per 30 s e attenuazione dei dati vecchi con età, stati distinti senza cancellare l’ultimo dato valido, metrica assente `n/d`, layout 2×2/3×2/4×3, test fake host HTTPS e screenshot rigenerato senza token; evidenze sanificate in `docs/fase-4-report.md`. #21 è chiusa; restavano aperte #22–#29 (onboarding, messaggi azionabili e variante Custom widget single-file in #24; verifica reale sul Pi in #26).
**Aggiornamento 19/12/2026 (Fase 3, #23):** setup guidato host/CA completato e verificato sul PC Windows e sul Raspberry Pi reali (PR #32): `install.ps1` gestisce CA/certificato con SAN IP ed export del solo `ca.crt`, stampa il riepilogo con comandi `scp`/`ssh` e offre `-Verify`; `tools/install-panel-ca.sh` installa la CA pubblica sul Pi in modo idempotente; evidenze sanificate in `docs/fase-3-setup-report.md`. #23 è chiusa; restavano aperte #22, #24–#29. #22 (temperatura CPU/ACL PawnIO) e #24 (onboarding, messaggi azionabili e Custom widget single-file) erano immediatamente avviabili in parallelo; #25 segue #24; #26 richiede #22, #24 e #25; #29 richiede approvazione esplicita dell’utente.
**Aggiornamento 19/12/2026 (Fase 3, #22):** temperatura CPU abilitata con ACL del device PawnIO ristretta a SYSTEM, Administrators e service account virtuale (`D:P(A;;GA;;;SY)(A;;GA;;;BA)(A;;GA;;;<SID>)`): `install.ps1` applica l’ACL in modo idempotente tramite `InstallerPawnio.ps1`, `uninstall.ps1` ripristina la security descriptor predefinita `D:P(A;;GA;;;SY)(A;;GA;;;BA)` e `-Verify` controlla l’ACL (device assente = avviso, ACL non conforme = errore azionabile); verificato sul PC target con HVCI attivo (`cpu.temp` numerico, `CPU Package`, nessun `cpu_temp_unavailable`; test negativo con altro account standard). Evidenze sanificate in `docs/fase-3-pawnio-acl-report.md`. #22 è chiusa; restano aperte #24–#29. #24 è la prossima avviabile, #25 segue #24, #26 richiede #24 e #25 (oltre a #20, #21, #22 e #23 chiuse), #29 richiede approvazione esplicita dell’utente.
**Aggiornamento 19/12/2026 (Fase 4, #24):** onboarding, messaggi azionabili e variante Custom widget single-file completati: messaggi distinti con azione per configurazione, TLS/CA, `401`/token, timeout/host irraggiungibile, schema e risposta non valida; `cpu.temp` assente mostrato `n/d` con nota `cpu_temp_unavailable`; testi di aiuto aggiornati; verifica manuale di connessione su `/v1/health` solo al tocco, senza richieste in `build` e senza toccare polling/cache; export single-file `exports/dms1e4_pc_stats_custom.dart` generato da `tools/export_custom_widget.py` e verificato come `customCodeWidgets` sull’`app-ref` fissato insieme all’add-on multi-file canonico. Evidenze sanificate in `docs/fase-4-onboarding-report.md`. #24 è chiusa; restano aperte #25–#29 (#25 prossima avviabile).
**Aggiornamento 20/12/2026 (Fase 5, #25):** guida utente passo-passo multi-dispositivo scritta in [`docs/install.md`](docs/install.md) e collegata da `README.md`: ruoli dei dispositivi, rete privata e prenotazioni DHCP, verifica pacchetto/checksum, PawnIO separato con consenso e stato `cpu.temp: n/d`/`cpu_temp_unavailable` senza PawnIO, comandi verificati per `host/build.ps1`, `host/install.ps1`, `tools/install-panel-ca.sh` via `scp`/`ssh`, `-Verify`, `curl` dal Pi, passaggi HomeCanvas sull’`app-ref` fissato (login con codice sul pannello, interruttore “Widgets written in Dart” in Settings → Display → Dashboard, Custom widget single-file per la Fase 5 e libreria di terze parti per #29), troubleshooting, manutenzione (IP, token, rinnovo/rotazione certificati), disinstallazione/ripristino e sicurezza. La guida è usata come copione in #26, finalizzata in #27 e tradotta in #28. #25 è chiusa; restano aperte #26–#29 (#26 prossima avviabile).
**Aggiornamento 20/12/2026 (Fase 5, #39 e dipendenze):** su richiesta dell’utente aggiunta la issue #39, un **wizard Windows guidato** per l’installazione del lato PC (servizio, certificato/CA, firewall, token), per l’installazione guidata della CA pubblica sul Pi via SSH e per la scelta esplicita su PawnIO: l’utente può installarlo con consenso e verifica di hash/firma (spiegazione breve e riferimenti ufficiali, nessun download/installazione silenziosa) oppure continuare senza PawnIO accettando `cpu.temp: n/d`/`cpu_temp_unavailable`. La issue è inserita nell’ordine di esecuzione dopo #25 e prima di #26, anche se il numero GitHub è successivo; blocca #26 e #27. Aggiornate le dipendenze di #26 (deve validare il percorso finale con il wizard e i due percorsi PawnIO), #27 (pacchetto privato e guida aggiornata includono il wizard), #28, #29 e #37; anche #37 (README con skill beautify) è ora esplicitamente nella tabella tra #28 e #29. Il wizard riusa il backend sicuro già testato e la dashboard HomeCanvas resta lo strumento per installare e configurare il widget; restano aperti #26–#29, #37 e #39, con #39 prossima avviabile.
**Aggiornamento 20/12/2026 (Fase 5, #39 implementazione):** implementati `host/PFMonitor.Setup/` (WinForms `PFMonitor.Setup.exe` self-contained single-file con UAC), `host/PFMonitor.Setup.Core/` (validazione, preflight rete `Private`/porta, parser output/errori, `TokenVault` in memoria, comandi, politica PawnIO, `install.json`, guardia CA pubblica), `host/build-wizard.ps1`, test `PFMonitor.Setup.Core.Tests` (64 casi), `PFMonitor.Setup.Tests` (7 casi Windows) e controlli statici PowerShell; aggiornati CI, `README.md`, `docs/install.md` (sezione 2 wizard come percorso principale, comandi manuali come fallback) e `docs/fase-5-wizard-report.md`. Il wizard riusa gli script esistenti, non scarica né include PawnIO, verifica hash/versione/firma e chiede conferma, mostra il token solo mascherato con copia e non lo scrive in log/file/riepiloghi, usa OpenSSH con password non salvate e trasferisce solo `ca.crt` pubblico. La verifica manuale end-to-end su PC/Pi puliti con e senza PawnIO resta in #26/#39 e non è dichiarata superata in questo report.
**Aggiornamento 20/12/2026 (Fase 5, #39 chiusa):** verifica manuale end-to-end eseguita su PC Windows e Raspberry Pi reali (PR #41): installazione pulita con nuovo token e nuova CA, CA pubblica sul Pi via OpenSSH, widget Custom con CPU/GPU e temperature numeriche, prova negativa artefatto PawnIO, `-Verify`, rotazione token, rinnovo certificato, rotazione CA con nuova CA sul Pi, disinstallazione senza e con `-RemoveData`, reinstallazione idempotente con conservazione di CA/certificati/token e installazione finale pulita con il wizard aggiornato; corretto il suggerimento sul token troncato (test anti-troncamento aggiunto); evidenze sanificate in `docs/fase-5-wizard-report.md` e guida aggiornata (sezione 2.9 sullo stato del servizio in background). Limite documentato e accettato dall'utente: il test visivo sul pannello senza PawnIO e il percorso di successo di **Riavvia device PawnIO e servizio** su questo PC richiedono un riavvio del PC (device in attesa di riavvio per un'operazione precedente); lato host `--once` senza ACL restituisce `cpu.temp: null`/`cpu_temp_unavailable` e il widget ha i test dedicati `n/d`, con verifica visiva rimandata in #26. Follow-up aperti #43 (download guidato di PawnIO dal repository ufficiale solo dopo consenso esplicito e con verifica obbligatoria hash/versione/firma) e #44 (icona tray/indicatore di stato del servizio in background). #39 è chiusa; restano aperte #26–#29, #37 e #42.
**Aggiornamento 20/12/2026 (Fase 4, #46 e dipendenze):** su richiesta dell'utente aggiunta la issue #46 per il **rifacimento grafico/layout responsive del widget `dms1e4_pc_stats`** sulla dashboard del Raspberry Pi: con tile più largo che alto il testo attuale diventa molto piccolo e quasi illegibile; il nuovo layout deve restare armonioso e leggibile anche con una dimensione al massimo e l'altra al minimo (CPU/GPU affiancate nei tile larghi e bassi, impilate nei tile quadrati/verticali, dimensioni minime leggibili, nessun overflow con testo ingrandito), con dimensioni consigliate documentate e limiti massimi/proporzione impostati se supportati da HomeCanvas. La issue è inserita nell'ordine di esecuzione dopo #39 e prima di #26, così il layout definitivo viene verificato nella validazione end-to-end sul Pi; richiede #21, #24 e #39 (chiuse) e blocca #26 e #27 (a valle #28, #37 e #29). Aggiornate le dipendenze di #26 e #27; restano aperti #26–#29, #37, #42, #43, #44, #45 e #46, con #46 prossima avviabile.
**Esito:** realizzabile. HTTPS con verifica TLS standard resta la scelta di sicurezza del progetto, non un requisito generale del catalogo per gli host locali. La Fase 0 deve dimostrare che il client HomeCanvas sul Pi si fida della CA installata nel trust store Linux. Niente eccezioni che accettino certificati non validi.

## 1. Decisioni di progetto

| Area | Decisione |
|---|---|
| Funzione | Un tile per un PC Windows: CPU %, temperatura CPU, GPU %, temperatura GPU. Nessun controllo remoto, storico o cloud. |
| Widget | Add-on Dart `dms1e4_pc_stats`, categoria Home lab, permission `network`; usa `httpClient()` di HomeCanvas, non effettua richieste in `build`. Nome visualizzato: “PC stats”. Layout responsive armonioso e leggibile in ogni proporzione, comprese le combinazioni estreme larghezza/altezza, con dimensioni consigliate documentate e limiti impostati se supportati da HomeCanvas (#46). |
| Host | Servizio Windows C# su .NET 10 LTS, con LibreHardwareMonitorLib e API HTTPS minimale. |
| Trasporto | HTTPS obbligatorio sulla LAN; il certificato deve essere attendibile dal Raspberry Pi. Nessun fallback HTTP e nessun bypass della verifica dei certificati. |
| Firewall | Regola in ingresso limitata al profilo privato, alla porta e **all’IP riservato del pannello**. Nessuna apertura all’intera subnet come fallback. Nessun port forwarding dal router. |
| Autenticazione | Bearer token opzionale nella v1, configurabile con `WidgetOption(kind: OptionKind.secret)` e attivabile con `install.ps1 -GenerateToken`. È una difesa aggiuntiva, non un vault: l’editor lo maschera, ma HomeCanvas lo salva come qualsiasi altra opzione. HTTPS e firewall ristretto all’IP del pannello restano obbligatori. |
| Privilegi | Il servizio prova a funzionare con un account virtuale dedicato e privilegi minimi, non `LocalSystem`. La temperatura CPU è un requisito funzionale: se PawnIO non è accessibile con i privilegi minimi, si sospende il piano e si chiede all'utente come procedere; non si cambia l'ambito né si eleva il servizio senza consenso. **Esito Fase 0 (18/12/2026):** con l'ACL predefinita del device PawnIO la temperatura CPU non è leggibile con privilegi minimi; l'utente ha deciso di implementare l'accesso tramite ACL del device ristretta al solo account del servizio (opzione B, issue #22), senza elevare il servizio. **Chiusura #22 (19/12/2026):** l'ACL del device PawnIO è ristretta a SYSTEM, Administrators e al solo SID del service account virtuale (`D:P(A;;GA;;;SY)(A;;GA;;;BA)(A;;GA;;;<SID>)`), senza ACE per `Users`/`Everyone`/`Authenticated Users`/`INTERACTIVE`; il servizio resta non amministratore e la deroga è applicata e ripristinata da `install.ps1`/`uninstall.ps1`. |
| PawnIO | Driver installato separatamente, con consenso esplicito e verifica dell'artefatto. A runtime, se manca o non funziona, il servizio può restituire `temp: null` senza interrompere le altre metriche. **Decisione 18/12/2026 e implementazione #22 (19/12/2026):** la temperatura CPU resta un requisito e viene mostrata; `install.ps1` imposta la security descriptor del device `ROOT\PAWNIO\0000` con accesso completo solo a SYSTEM, Administrators e service account virtuale (`D:P(A;;GA;;;SY)(A;;GA;;;BA)(A;;GA;;;<SID>)`), `uninstall.ps1` ripristina la security descriptor predefinita `D:P(A;;GA;;;SY)(A;;GA;;;BA)`. Se PawnIO manca o il device non è accessibile il servizio restituisce `cpu.temp: null` con `cpu_temp_unavailable` e il widget mostra `n/d`; l'installer non scarica né installa PawnIO automaticamente. Il wizard (#39) presenta la scelta esplicita tra installare PawnIO (spiegazione breve non allarmistica, riferimenti ufficiali PawnIO/LibreHardwareMonitor, verifica di hash e firma) o accettare `cpu.temp: n/d`; nessuna installazione silenziosa e nessun artefatto incluso nel pacchetto senza verifica di licenza e ridistribuzione. |
| Percorso utente | Installazione e configurazione multi-dispositivo: piccolo programma Windows guidato (#39) per host, CA/certificato, firewall, token, CA pubblica sul Pi via SSH guidato e scelta PawnIO (con riferimenti e alternativa `cpu.temp: n/d`); widget installato dalla dashboard HomeCanvas (libreria di terze parti dopo #29 o Custom widget nella prova locale); interruttore "Widgets written in Dart" sul pannello fisico; editor HomeCanvas dal browser di un PC o telefono con codice mostrato sul Pi. La dashboard non installa programmi sul PC né ottiene privilegi amministrativi sul Pi. Nessuna tastiera sul Pi e nessun passaggio manuale non documentato; dettagli in [`docs/install.md`](docs/install.md) (#25, aggiornata con #39). |
| Setup guidato | `install.ps1` genera ed esporta CA e certificato server, stampa indirizzo, percorso della CA e comandi esatti per il Pi e offre una verifica finale (#23); `tools/install-panel-ca.sh` installa e verifica la CA pubblica sul Pi (#23); il widget espone messaggi azionabili e una variante single-file per Custom widgets (#24); la guida passo-passo multi-dispositivo (#25) è usata come copione nella validazione #26; il wizard Windows guidato (#39) riusa lo stesso backend sicuro, guida la CA sul Pi via SSH e la scelta PawnIO senza allentare i vincoli di sicurezza né scaricare/installare silenziosamente PawnIO. |
| Pubblicazione | Il repository `PFMonitor` resta privato durante l’implementazione, con layout monorepo. Al termine, dopo approvazione esplicita dell’utente, verrà reso pubblico come libreria HomeCanvas di terze parti e verrà aperta una PR per integrare il widget nel catalogo ufficiale. La verifica dell’installazione dalla libreria tramite indice pubblico è tracciata in #29 e avviene solo dopo #28 e approvazione esplicita. Nessuna pubblicazione o PR al catalogo prima di allora. |
| Documentazione | Durante lo sviluppo la documentazione resta in italiano. Prima di chiudere il progetto, come ultimo passo della Fase 6, tutta la documentazione del repository (`README.md`, `docs/*` inclusa la guida utente `docs/install.md`, `PIANO_PC_STATS.md`, `AGENTS.md`) va tradotta in inglese (issue #28), mantenendo invariati identificatori, percorsi, comandi, codici `issues` e contratti JSON. |

HTTPS è scelto per proteggere traffico e token sulla LAN. Non è corretto presentarlo come vincolo generale del catalogo per gli indirizzi locali: il controllo corrente di `catalogue.py` rifiuta HTTP verso host pubblici ma accetta indirizzi privati/locali; il widget ufficiale Servers usa Glances in rete locale. Per questa API il piano mantiene comunque HTTPS e rifiuta certificati non attendibili. HomeCanvas include `OptionKind.secret`: maschera il valore nell’editor, ma non lo cifra nel file di configurazione. Il client dell’app supporta Dio, timeout configurabili e redirect disabilitabili.

Fonti:

- [Regole per gli add-on HomeCanvas](https://github.com/vwillcox/HomeCanvas-Widgets/blob/main/CONTRIBUTING.md)
- [Controllo corrente del catalogo](https://github.com/vwillcox/HomeCanvas-Widgets/blob/main/tools/catalogue.py)
- [Widget Servers](https://github.com/vwillcox/HomeCanvas-Widgets/tree/main/widgets/servers)
- [Client HTTP HomeCanvas](https://raw.githubusercontent.com/vwillcox/HomeCanvas/main/lib/services/http_client.dart)
- [Descrizione dei widget HomeCanvas](https://raw.githubusercontent.com/vwillcox/HomeCanvas/main/lib/dashboard/widgets/README.md)
- [Definizione di `OptionKind.secret`](https://github.com/vwillcox/HomeCanvas/blob/main/lib/dashboard/widget_registry.dart)

## 2. Fase preliminare obbligatoria: fattibilità sul sistema reale

Prima di costruire il servizio completo si prova, sul PC Windows e sul Raspberry Pi target, quanto segue:

1. .NET 10 e LibreHardwareMonitorLib leggono le metriche disponibili sul PC.
2. Temperatura CPU con PawnIO, HVCI/Integrità della memoria attiva e account di servizio non amministratore. La temperatura CPU è una delle quattro metriche richieste: se non è leggibile con i privilegi minimi, interrompere la fase e chiedere all’utente se accettare la metrica mancante o approvare una soluzione con i privilegi strettamente necessari.
3. Utilizzo e temperatura GPU; fallback GPU via PDH quando LHM non espone l’utilizzo.
4. Certificato HTTPS valido per l’indirizzo usato dal widget, attendibile dal trust store Linux del Pi e accettato da Dio senza callback che ignorino gli errori TLS.
5. Regola Windows Firewall raggiungibile dal Pi ma non da un altro host della LAN.
6. L’host rispetta, o si avvicina, al budget di memoria e CPU misurato.

**Certificati:** in v1 si usa un indirizzo IPv4 locale con prenotazione DHCP. Anche l’indirizzo del Pi va mantenuto stabile con prenotazione DHCP, perché la regola firewall usa l’IP esatto del pannello. Il certificato del server deve includere l’IP del PC nei Subject Alternative Names. Una CA locale firma il certificato server; sul Pi si installa solo il certificato pubblico della CA. La chiave privata del certificato server resta accessibile al servizio; la chiave privata della CA non viene usata dal servizio. L’installazione della CA nel trust store richiede accesso amministrativo al Pi: la esegue l’utente tramite `tools/install-panel-ca.sh` e i comandi `scp`/`ssh` documentati (#23/#25), non chi opera soltanto dall’editor HomeCanvas. Dopo l’installazione si aggiornano i certificati e si riavvia HomeCanvas. Documentare scadenza, rinnovo e rotazione della CA e del certificato server. Se Flutter/Dart sul Pi non riconosce la CA dal trust store di sistema, la Fase 0 si ferma: niente downgrade a HTTP o TLS disabilitato.

**Gate di fattibilità:** non si avvia la Fase 1 finché i test TLS e di isolamento firewall non funzionano. La temperatura CPU è anche un gate funzionale. Se fallisce con i privilegi minimi, fermarsi e chiedere all'utente una decisione prima di proseguire.

### Esito Fase 0 (18/12/2026)

La Fase 0 si conclude con esito **GO con riserva tracciata**; evidenze sanificate in `docs/fase-0-report.md` e nella issue #1.

- **Superati:** TLS con verifica standard dal client HomeCanvas/Dio reale sul Pi (CA locale di test nel trust store di sistema, rifiuto di CA sconosciuta e SAN errato, nessun listener HTTP), regola firewall ristretta a TCP/porta/profilo privato/IP esatto del Pi con blocco verificato da un secondo host LAN, lettura GPU/CPU usage e fallback PDH con account dedicato a privilegi minimi e HVCI attivo.
- **Riserva #22 (risolta il 19/12/2026):** con l'ACL predefinita del device PawnIO (`D:P(A;;GA;;;SY)(A;;GA;;;BA)`) la temperatura CPU non era leggibile da un account non amministratore (accesso negato, `cpu.temp: null`). Su decisione esplicita dell'utente (18/12/2026) la metrica è stata implementata con l'opzione B: ACL del device PawnIO ristretta al solo SID dell'account dedicato del servizio, senza elevare il servizio e senza `LocalSystem`; `install.ps1` la applica in modo idempotente, `uninstall.ps1` ripristina la security descriptor predefinita e `-Verify` la controlla. Verificato sul PC target con HVCI attivo: `cpu.temp` numerico (`CPU Package`), `issues` senza `cpu_temp_unavailable`, test negativo con altro account standard; evidenze sanificate in `docs/fase-3-pawnio-acl-report.md`.
- **Budget risorse (probe temporaneo):** CPU a riposo ≈ 0% e media allo 0,16% della capacità totale con polling ogni 2 s (sotto il budget <0,5%); working set 77–84 MB, oltre l'obiettivo ≤40 MB. Il probe non è il servizio definitivo: il budget di memoria va verificato e ottimizzato in Fase 3 (o rivisto esplicitamente).
- **Revisione budget (19/12/2026, Fase 3 #20):** misure sul servizio definitivo: working set 61,85 MB medi a riposo e 65,90 MB medi in polling, private bytes 17,47–19,39 MB, CPU 0,000% a riposo e 0,191% della capacità totale in polling. Su decisione esplicita dell'utente il budget è rivisto in: working set ≤ 80 MB, private bytes ≤ 25 MB, CPU media < 0,5% al polling ogni 2 s e ≈ 0 a riposo. Evidenze in `docs/fase-3-report.md`.

## 3. Architettura e protocollo

```text
HomeCanvas sul Raspberry Pi
  widget Dart → HTTPS /v1/stats
                  ↓
PC Windows
  servizio C# → campionamento CPU / GPU / temperature
```

- Il pannello interroga il PC direttamente; l’host non usa cloud, broker o telemetria.
- Il servizio accetta solo `GET /v1/stats` e `GET /v1/health`, non espone comandi di controllo. Se il token è configurato, entrambi richiedono `Authorization: Bearer`; altrimenti l’accesso è limitato dal firewall all’IP del pannello.
- Il listener non accetta HTTP. In v1 gli indirizzi sono IPv4 privati, con porta predefinita `8765`. HTTPS è una scelta deliberata di sicurezza per la LAN, non un requisito generale del catalogo per host privati.
- Il client disabilita i redirect; usa solo il percorso fisso previsto. L’input non accetta credenziali, query o percorsi arbitrari.
- L’endpoint health restituisce solo stato e versione, senza hostname né dati hardware.
- Le richieste concorrenti condividono il campionamento in corso; limiti a connessioni e richieste evitano che il polling o richieste ripetute facciano proliferare i campioni.
- Timeout widget: connessione 2 s, risposta 4 s.

### Contratto JSON, schema 1

```json
{
  "schema": 1,
  "host": "DESKTOP-PC",
  "time": "2026-12-16T22:30:00Z",
  "cpu": { "name": "AMD Ryzen 7 5800X", "usage": 12.4, "temp": 54.0 },
  "gpu": {
    "name": "NVIDIA GeForce RTX 4070",
    "usage": 33.0,
    "temp": 61.0,
    "tempKind": "core"
  },
  "issues": []
}
```

- `time` è UTC e indica il momento del campionamento.
- Percentuali e temperature sono numeriche e validate; valori non validi o non disponibili diventano `null`.
- `tempKind` distingue almeno core e hotspot: non sono temperature intercambiabili.
- Gli errori delle singole metriche non invalidano l’intera risposta. `issues` usa codici brevi e documentati (ad esempio `cpu_temp_unavailable` quando la temperatura CPU non è disponibile, per esempio con PawnIO assente o ACL non configurata, e `gpu_usage_unavailable`).
- Schema non supportato, risposta inattesa, TLS non valido e host irraggiungibile sono mostrati separatamente dal widget.

## 4. Host Windows

### Stack e distribuzione

- Core con logica pura `net10.0`, testabile su Linux; host `net10.0-windows`.
- `.NET 10 LTS` è una scelta valida: al 17/12/2026 la policy Microsoft indica supporto fino al 14/11/2028. .NET 8 è fuori supporto dal 10/11/2026. La distribuzione self-contained, però, non riceve automaticamente le patch del runtime: ogni aggiornamento di sicurezza deve produrre e installare un nuovo pacchetto.
- Fissare una versione stabile esatta di LibreHardwareMonitorLib e aggiornarla deliberatamente, senza wildcard. La documentazione LHM corrente elenca .NET 10 e l’uso di PawnIO; la compatibilità va comunque provata sull’hardware target.
- Pubblicazione self-contained single-file per `win-x64`, Workstation GC e ReadyToRun. Niente trimming o NativeAOT nella prima versione: si considerano solo dopo misure e test di compatibilità.
- La CI esegue test Core su Ubuntu e build/test host su Windows. Le action GitHub vanno fissate a commit. I job di verifica hanno permessi in sola lettura; solo il job che pubblica l’indice `catalogue` riceve `contents: write`, limitato al branch previsto.

Fonti:

- [Policy ufficiale di supporto .NET](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core)
- [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor)
- [PawnIO in LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/wiki/PawnIO)

### Campionamento

- **CPU:** `GetSystemTimes` con delta tra campioni; il primo dato dopo avvio, inattività o ripresa da sleep serve da baseline e non produce una percentuale artificiale. La documentazione Microsoft specifica che oltre 64 processori la funzione riporta solo il gruppo del processore primario: il caso va documentato o rilevato come non supportato.
- **GPU:** prima si usa il sensore LHM disponibile. Se manca, PDH `GPU Engine` filtrato per il LUID identificato tramite DXGI. Si aggregano i processi per singolo engine fisico e si espone il massimo utilizzo tra gli engine dell’adattatore, non una somma indiscriminata di schede o tipi di engine. Se LUID o GPU non sono identificabili, `usage` è `null`.
- **Temperatura CPU:** sensori LHM con PawnIO, in ordine di preferenza package, Tctl/Tdie e media core; fallback alla core più calda. Con PawnIO installato e ACL dedicata impostata da `install.ps1` (issue #22) l’account del servizio legge i sensori con privilegi minimi; se il device PawnIO manca o non è accessibile/ACL non configurata il risultato è `null` con codice `issues` `cpu_temp_unavailable`.
- **Temperatura GPU:** core preferito, hotspot solo se il tipo viene indicato nel JSON; se manca il sensore, `null`.
- Le letture sono serializzate: una sola routine può aggiornare i sensori per volta. Gli errori CPU non devono interrompere la raccolta GPU e viceversa.
- Un campione freddo può richiedere due letture distanziate circa 300–500 ms. Per richieste successive si riusa una cache breve. Il servizio non campiona a vuoto: dopo circa 15 s senza richieste sospende gli aggiornamenti; il primo campione dopo una pausa ricalcola la baseline.

Fonte:

- [Documentazione Microsoft di `GetSystemTimes`](https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-getsystemtimes)

### Installazione e sicurezza

- Servizio Windows senza GUI. Modalità CLI `--once`, `--version` e `--rotate-token`; la rotazione richiede privilegi amministrativi e non ristampa mai il token precedente.
- Account virtuale dedicato, service SID e ACL minime. `LocalSystem` non è il default. Se il servizio non riesce a leggere una metrica con privilegi minimi, può restituire `null`; per la temperatura CPU l’accesso al solo device PawnIO è concesso tramite ACL dedicata al service account (#22), senza elevare il servizio e senza ACE per utenti interattivi/`Users`/`Everyone`/`Authenticated Users`/`INTERACTIVE`.
- `install.ps1` richiede elevazione solo per servizio, firewall e configurazione del certificato; richiede IP del pannello e porta. Non scarica né installa PawnIO automaticamente. Se il device `ROOT\PAWNIO\0000` è presente, imposta in modo idempotente la sua security descriptor con SDDL minimale `D:P(A;;GA;;;SY)(A;;GA;;;BA)(A;;GA;;;<SID>)` (accesso completo solo a SYSTEM, Administrators e service account); se il device manca avvisa e lascia `cpu.temp: null` con `cpu_temp_unavailable` finché PawnIO non viene installato separatamente e l’installer non viene rieseguito. La modifica può richiedere un riavvio del PC (o la reinstallazione/riavvio del device con `pnputil /restart-device "ROOT\PAWNIO\0000"` e riavvio del servizio) per essere effettiva. Genera e gestisce in modo idempotente CA locale e certificato server con SAN `IP:<IP del PC>`, esporta il solo certificato pubblico della CA in un percorso documentato, stampa un riepilogo finale con URL HTTPS, percorso della CA e comandi esatti `scp`/`ssh` per il Pi, e offre un controllo di verifica post-installazione (`-Verify` o equivalente) di servizio, listener HTTPS, firewall, ACL PawnIO (se presente) e `GET /v1/health` con CA e token quando previsto (#23). Il token, se generato, resta mostrato una sola volta e non compare in file di riepilogo o log.
- `tools/install-panel-ca.sh` (issue #23) è idempotente, installa solo il certificato pubblico della CA in `/usr/local/share/ca-certificates/`, esegue `update-ca-certificates`, riavvia il servizio systemd utente di HomeCanvas se presente, verifica la catena con `openssl verify` e stampa un esito chiaro; non richiede né salva chiavi private. La guida #25 riporta i comandi esatti da eseguire via SSH da un altro computer; il wizard #39 può eseguire gli stessi comandi da PC via OpenSSH chiedendo la password all’utente senza salvarla, mai dall’editor HomeCanvas.
- Un wizard Windows guidato (#39) accompagna l’utente finale nell’installazione e manutenzione del lato PC: verifica integrità/versione, rileva rete `Private` e IP, riusa `install.ps1` per servizio/firewall/CA/certificato/token, guide alla CA sul Pi via SSH e mette alla scelta PawnIO (con riferimenti ufficiali, verifica hash/firma e alternativa `cpu.temp: n/d`) o il proseguimento senza PawnIO; token mostrato una sola volta con copia, nessun segreto in log/file, verifica finale e azioni di rotazione token/rinnovo/rotazione certificati/disinstallazione. Non introduce fallback HTTP, aperture subnet, `LocalSystem`, bypass TLS o modifiche a HVCI/blocklist.
- PawnIO si installa separatamente, con conferma esplicita. Verificare firma, publisher e versione dell'installer specifico; non disabilitare HVCI o la blocklist driver. L'esatta licenza e ridistribuzione dell'artefatto ufficiale vanno verificate prima di includerlo nel pacchetto: sorgenti e binari non vanno trattati come automaticamente equivalenti. Il wizard #39 cita i riferimenti ufficiali (https://github.com/namazso/PawnIO e https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/wiki/PawnIO) e i dati verificati in Fase 0 (PawnIO 2.2.0, SHA-256 `1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032`, firma `namazso.eu`). La deroga ACL (#22) riguarda solo il device `ROOT\PAWNIO\0000` e il SID del service account; `uninstall.ps1` ripristina la security descriptor predefinita `D:P(A;;GA;;;SY)(A;;GA;;;BA)` senza disinstallare PawnIO.
- Con `-GenerateToken`, generare un token casuale ad alta entropia. Il token in chiaro viene mostrato una sola volta sulla console dell’installazione, non passato come argomento di processo, scritto nei log o salvato in un file sul PC Windows. Sul PC si conserva soltanto il suo hash, protetto da ACL. `HomeCanvasPcStats.exe --rotate-token` invalida il token precedente, ne genera uno nuovo, aggiorna atomicamente l’hash e mostra il nuovo valore una sola volta; richiede privilegi amministrativi. Il confronto è a tempo costante. Dopo la rotazione l’utente deve aggiornare l’opzione secret nel widget. La copia del token nelle opzioni HomeCanvas resta in chiaro nel file di configurazione del Pi, anche se il browser la maschera.
- Configurazione, hash del token (se abilitato) e chiave del certificato in `%ProgramData%\HomeCanvasPcStats\`, ACL limitate ad amministratori e account del servizio. Nessun dato di polling scritto su disco; errori critici nell’Event Log, senza segreti.
- Firewall: solo TCP, programma del servizio, porta scelta, profilo privato e IP esatto del pannello. L’installer deve essere idempotente e l’uninstaller rimuovere soltanto le proprie regole e il proprio servizio.
- Nessun endpoint o listener esposto su profilo pubblico. Non configurare port forwarding sul router.

Fonti:

- [PawnIO e licenza sorgente](https://github.com/namazso/PawnIO)
- [PawnIO in LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/wiki/PawnIO)
- [Raccomandazioni Microsoft per regole firewall](https://learn.microsoft.com/en-us/windows/security/operating-system-security/network-security/windows-firewall/rules)

## 5. Widget HomeCanvas

- Add-on `dms1e4_pc_stats`, categoria Home lab, icona 🖥️, dimensione predefinita e consigliata 3×3 (3×2 e 4×3 alternative consigliate), minima 2×2, `fitsItself: true`; eventuali limiti massimi o di proporzione supportati da HomeCanvas sono verificati e impostati in #46. `dms1e4_pc_stats` è l’identificatore stabile di cartella e tipo; il nome visualizzato è “PC stats”.
- `addon.json` dichiara `permissions: ["network"]`. Il widget usa il client HomeCanvas con timeout 2/4 s e `followRedirects: false`.
- Opzioni: `address` (HTTPS con IP privato e porta), `name` (etichetta facoltativa), `refresh` (2/3/5/10 s, default 2) e `token` (`OptionKind.secret`, vuoto se il servizio non richiede autenticazione). La configurazione del token è facoltativa e coerente con `install.ps1 -GenerateToken`.
- Il campo `secret` è mascherato solo nell’interfaccia: HomeCanvas lo salva nella configurazione senza cifrarlo. Non inserire mai il token in screenshot, log, test registrati o repository. Aggiungere una nota nel README sul fatto che il token è difesa in profondità e sulla fiducia richiesta al codice Dart installato.
- **Nessuna tastiera del Raspberry Pi richiesta e percorso multi-dispositivo:** il lato PC è guidato dal wizard Windows (#39) che installa host, certificato/CA, firewall e token e guida la CA pubblica sul Pi via SSH; la dashboard HomeCanvas serve per widget e tile. L’utente apre l’editor HomeCanvas nel browser di un PC o telefono collegato alla stessa rete (`http://<pi>:8090` o nome host), accede con il codice temporaneo mostrato sul pannello, attiva **Impostazioni → Display → Dashboard → “Widgets written in Dart”** sul pannello stesso (l’editor non può attivarlo), aggiunge la libreria di terze parti `dms1e4/PFMonitor` dopo la pubblicazione (#29) oppure carica la variante Custom widget single-file (#24) per la prova locale, aggiunge il tile su una pagina di test e inserisce o incolla indirizzo e token nelle sue impostazioni; non deve digitare sul kiosk. Se si usa la CA locale, la sua installazione amministrativa sul Pi non è eseguibile dall’editor: la esegue il wizard #39 dal PC con gli stessi comandi `scp`/`ssh` di `tools/install-panel-ca.sh` (#23/#25) oppure l’utente li esegue manualmente via SSH; lo script installa la CA nel trust store, aggiorna i certificati e riavvia HomeCanvas. Il nome dell’unità di servizio e i passaggi esatti sono verificati nella Fase 0. Il wizard e la console Windows mostrano una sola volta indirizzo e token per la configurazione; non salvano un riepilogo contenente il token. La guida utente passo-passo multi-dispositivo, con verifica di ogni passo e troubleshooting, è in [`docs/install.md`](docs/install.md) (#25), aggiornata con il wizard #39 e usata come copione in #26.
- **Onboarding, messaggi azionabili e Custom widget (issue #24):** oltre alla UI e agli stati di errore di #21, i messaggi del widget indicano l’azione da compiere (indirizzo mancante o non valido, errore TLS/CA, `401`/token errato o mancante, host irraggiungibile, schema non supportato, risposta non valida, metrica assente) senza cancellare l’ultimo dato valido; `cpu.temp` assente è mostrato come `n/d` senza falsi allarmi e i testi di aiuto delle opzioni spiegano esempio HTTPS, token facoltativo/rotazione e salvataggio in chiaro da HomeCanvas. Per la prova locale si fornisce una variante o export single-file compatibile con la pagina **Custom widgets** di HomeCanvas (un solo `.dart`, dichiarazione `final widgetType = DashboardWidgetType(...)`, nessun import di file propri non caricati), mantenendo valido l’add-on multi-file di libreria. Se compatibile con HomeCanvas, valutare un controllo di connessione/setup esplicito basato su `/v1/health`; in alternativa il controllo resta lato host (#23).
- Polling solo quando visibile, con fetch immediato alla riapparizione. Nessuna richiesta in `build`.
- Cache in memoria, LRU fino a 16 destinazioni, ultimo dato valido per 30 s. Dati vecchi sono attenuati e accompagnati dalla loro età; non sono presentati come aggiornati.
- Stati: configurazione mancante, lettura iniziale, dati validi, singola metrica assente, errore TLS, host non raggiungibile, schema inatteso. Un errore non cancella l’ultimo dato buono.
- **Layout responsive e rifacimento grafico (issue #46):** oltre a 2×2, 3×2 e 4×3 con tema HomeCanvas, il widget deve restare armonioso e leggibile in tutte le proporzioni, comprese le combinazioni estreme con una dimensione al massimo e l'altra al minimo. I tile larghi e bassi dispongono CPU e GPU affiancate sfruttando la larghezza; i tile quadrati o verticali le mantengono impilate; i tile stretti e alti compattano header e metriche. Le dimensioni del testo e degli elementi seguono breakpoint basati su `constraints` e rapporto d'aspetto, con una soglia minima leggibile sul pannello del Pi e senza che `FittedBox` riduca indiscriminatamente percentuali e temperature. Test con testo ingrandito (1,0/1,6/2,0), nomi lunghi e proporzioni estreme, senza overflow. Le dimensioni consigliate (3×3 predefinita, 3×2, 4×3, minima 2×2) e i limiti pratici sono documentati in `docs/install.md`/`README.md`; nel contratto HomeCanvas sull'`app-ref` fissato si verifica se esistono limiti massimi o di proporzione e, se supportati, si impostano, altrimenti si compensa con il layout adattivo senza forzare l'`app-ref`. La variante single-file `exports/dms1e4_pc_stats_custom.dart` e lo screenshot vengono rigenerati con i test.
- Le soglie colore sono indicative e basate sul tema; non si applica una soglia identica a core e hotspot.

### Compatibilità e distribuzione

Il widget va costruito contro il `app-ref` e la versione Flutter fissati dal repository HomeCanvas-Widgets; `minApp` indica la versione realmente testata, almeno 2.1.0 per l’opzione secret, non un generico “2.x”. Il repository `PFMonitor` resta privato durante l’implementazione e usa un layout monorepo; la parte widget deriva dal template corrente della libreria personale, mantenendo `tools/`, `.github/workflows/check.yml`, `app-ref`, `.flutter-version`, `templates/` e i test necessari. La cartella e il tipo usano il nome distintivo `dms1e4_pc_stats` per ridurre collisioni future. Al termine dell’implementazione, dopo approvazione esplicita dell’utente, il repository verrà reso pubblico e verrà aperta una PR per integrare il widget nel catalogo ufficiale HomeCanvas; la libreria viene aggiunta al pannello dopo tale approvazione. HomeCanvas la presenta come non verificata e l’add-on Dart richiede che l’interruttore “Widgets written in Dart” venga attivato fisicamente sul pannello. Finché il repository è privato la libreria di terze parti non è leggibile da HomeCanvas (la pagina legge `raw.githubusercontent.com` senza autenticazione): in Fase 5 si prova l’upload come Custom widget tramite la variante single-file di #24 e la build locale, mentre la prova dalla libreria di terze parti è in #29 dopo pubblicazione e approvazione esplicita. La guida #25 riporta i passaggi esatti e verificati di entrambi i percorsi.

Fonte:

- [Librerie di terze parti HomeCanvas](https://raw.githubusercontent.com/vwillcox/HomeCanvas-Widgets/main/docs/your-own-library.md)

## 6. Test e criteri di accettazione

### Host

- Unit test per delta CPU, reset della baseline, parsing PDH/LUID, aggregazione GPU, selezione sensori e JSON con null.
- Test autenticazione: token assente quando richiesto, token errato, token valido, rotazione e confronto a tempo costante; verifica che log ed errori non contengano il token.
- Test Windows reale: servizio, TLS, firewall, account non amministratore, sospensione/ripresa, driver presente e assente, HVCI attivo, PC senza GPU dedicata.
- Test installer e setup guidato (#23): generazione/esportazione di CA e certificato server con SAN, idempotenza, contenuto minimo del riepilogo finale, assenza di token in file/log e verifica post-installazione; test manuale di `tools/install-panel-ca.sh` sul Pi con evidenze sanificate.
- Test wizard Windows guidato (#39): validazione input/IP/rete, installazione idempotente riusando `install.ps1`, gestione token senza leak in log/file, guida CA sul Pi via SSH, scelta PawnIO con consenso e verifica artefatto oppure proseguimento con `cpu.temp: n/d`, verifica finale e disinstallazione/ripristino; prove manuali su PC pulito con e senza PawnIO.
- Test ACL PawnIO (#22): SDDL minimale con soli SYSTEM/Administrators/service SID e assenza di ACE per `Users`/`Everyone`/`Authenticated Users`/`INTERACTIVE`, roundtrip binario, applicazione idempotente e ripristino della security descriptor predefinita, service account non amministratore; verifica reale sul target con HVCI attivo, `cpu.temp` numerico e test negativo con altro account standard (evidenze in `docs/fase-3-pawnio-acl-report.md`).
- Verificare che un host LAN diverso dal Pi non raggiunga l’API; verificare che una CA sconosciuta o un certificato con SAN errato venga rifiutato. Verificare separatamente il comportamento con token abilitato e senza token.
- Confrontare le letture con Task Manager e HWiNFO; documentare che i risultati dipendono da hardware e driver.
- Misurare working set, CPU, traffico, tempi a freddo e comportamento a riposo. Obiettivo rivisto e approvato dall'utente il 19/12/2026 (Fase 3, #20): working set ≤ 80 MB, private bytes ≤ 25 MB, media CPU sotto 0,5% della capacità totale al polling a 2 s, circa zero CPU senza richieste. Sono obiettivi misurati sul servizio reale in `docs/fase-3-report.md`, non promesse.

### Widget e integrazione

- `flutter analyze`, test Flutter e controlli `catalogue.py check`/build sull’`app-ref` fissato.
- Fake host HTTPS per testare risposta completa, null, JSON invalido, schema sconosciuto, timeout, errore TLS, offline, token valido/errato, recupero, cache e limiti LRU.
- Test di polling solo visibile, cambio indirizzo, layout e messaggi azionabili; test della variante single-file Custom widget e dell’upload reale dalla pagina Custom widgets di HomeCanvas sull’`app-ref` fissato (#24).
- Test del layout responsive (#46): proporzioni 2×2, 3×2, 4×3, larghe/basse (es. 4×2, 6×2) e strette/alte (es. 2×4, 2×6), testo a scala 1,0/1,6/2,0, nomi lunghi, tutti gli stati e assenza di overflow; verifica dei limiti HomeCanvas e delle dimensioni consigliate documentate; verifica visiva sul Pi reale alla dimensione consigliata e alle combinazioni estreme con screenshot ed export single-file rigenerati.
- Sul Pi: upload Custom widget tramite la variante single-file (#24) e prova su una pagina di test senza modificare pagine esistenti; la prova tramite libreria di terze parti è rinviata a #29 dopo pubblicazione e approvazione esplicita, perché HomeCanvas legge `raw.githubusercontent.com` senza autenticazione.
- Percorso utente da zero (#25/#26/#39): un utente non sviluppatore completa installazione e configurazione usando il wizard Windows guidato (#39) e la dashboard HomeCanvas, da PC e Pi puliti, senza tastiera sul Pi, senza digitare comandi manuali e senza passaggi non documentati; verificare entrambi i percorsi PawnIO (con consenso e verifica hash/firma, temperatura CPU numerica) e senza PawnIO (`cpu.temp: n/d`/`cpu_temp_unavailable`), registrando esiti e lacune.
- Prova di durata consigliata 12–24 h, includendo almeno uno sleep/wake del PC.

**Criteri bloccanti:** niente accettazione indiscriminata dei certificati, firewall esatto verificato, nessun accesso da host LAN non autorizzato, nessun errore di build o overflow. HTTPS è richiesto dal progetto anche se il controllo del catalogo ammette HTTP verso host privati. La temperatura CPU non può essere dichiarata mancante senza una decisione esplicita dell'utente, perché fa parte delle quattro metriche richieste: il 18/12/2026 l'utente ha deciso di mantenere temporaneamente `cpu.temp: null` e di implementarla con la issue #22 (opzione B), chiusa il 19/12/2026; nel wizard #39 l'utente sceglie esplicitamente se installare PawnIO oppure accettare `cpu.temp: n/d`. In Fase 5 il percorso utente finale (wizard #39, dashboard HomeCanvas e guida #25 aggiornata) deve essere completato da zero senza comandi manuali non necessari e senza passaggi non documentati; la verifica della libreria di terze parti con indice pubblico avviene solo dopo pubblicazione e approvazione esplicita (#29).

## 7. Repository, release e fasi

Struttura prevista:

```text
host/
  HomeCanvasPcStats.Core/
  HomeCanvasPcStats/
  HomeCanvasPcStats.Tests/
  InstallerPawnio.ps1        # ACL device PawnIO ristretta al service account (#22)
  install.ps1
  uninstall.ps1
  build.ps1
widgets/dms1e4_pc_stats/
  addon.json
  dms1e4_pc_stats.dart
  test/
  screenshot.png
tools/                       # strumenti e controlli della libreria HomeCanvas
  fake_host.py
  install-panel-ca.sh        # installazione CA sul Pi, eseguibile via SSH
.github/workflows/check.yml  # verifica e pubblicazione dell'indice catalogue
app-ref
.flutter-version
templates/
docs/api.md
docs/fase-3-pawnio-acl-report.md # evidenze ACL PawnIO e temperatura CPU (#22)
docs/install.md              # guida utente passo-passo multi-dispositivo (#25, #27; tradotta in #28)
README.md
LICENSE
```

`PFMonitor` è un monorepo: host, widget, strumenti e template della libreria HomeCanvas convivono nella stessa radice. Il repository resta privato durante tutte le fasi; solo al termine dell’implementazione, dopo approvazione esplicita dell’utente, verrà reso pubblico e verrà aperta una PR per integrare il widget nel catalogo ufficiale HomeCanvas. Ogni fase procede su un branch dedicato creato da `main` aggiornato e tramite PR verso `main`, con check CI richiesti verdi ed evidenze sanificate.

### Ordine di esecuzione e dipendenze tra issue

Le issue #20–#29 sono state numerate in ordine di esecuzione; il 20/12/2026 si sono aggiunte #39 (wizard Windows guidato, eseguita tra #25 e #46), #37 (README con skill beautify, tra #28 e #29), #46 (rifacimento grafico/layout responsive del widget, eseguita tra #39 e #26), oltre ai follow-up #42–#45, quindi l’ordine di esecuzione è quello della tabella e non sempre coincide con il numero GitHub. #20 è chiusa il 19/12/2026 (`docs/fase-3-report.md`), #21 è chiusa il 19/12/2026 (`docs/fase-4-report.md`), #23 è chiusa il 19/12/2026 (PR #32, `docs/fase-3-setup-report.md`), #22 è chiusa il 19/12/2026 (`docs/fase-3-pawnio-acl-report.md`), #24 è chiusa il 19/12/2026 (`docs/fase-4-onboarding-report.md`), #25 è chiusa il 20/12/2026 (`docs/install.md`) e #39 è chiusa il 20/12/2026 (PR #41, `docs/fase-5-wizard-report.md`); restano attive #26–#29, #37, #42, #43, #44, #45 e #46. Una issue si considera avviabile solo quando tutte le sue dipendenze bloccanti sono chiuse; #46 è la prossima avviabile e richiede #21, #24 e #39 (chiuse); #26 richiede #25, #39 e #46 (oltre a #20–#24 chiuse); #27 richiede #26, #25, #39 e #46; #28 richiede #26 e #27 (e #39/#46 a monte); #37 richiede #28 e i documenti aggiornati; #29 richiede #27, #28, #37 e approvazione esplicita dell’utente. I follow-up #42–#45 non bloccano #46/#26/#27.

| Ordine | Issue | Attività | Dipendenze bloccanti | Note |
|---:|---|---|---|---|
| 1 | #20 (chiusa) | Fase 3: servizio Windows, TLS, installer/uninstaller e firewall di base | #1, #3 (chiuse) | completata e verificata il 19/12/2026; evidenze in `docs/fase-3-report.md` |
| 2 | #21 (chiusa) | Fase 4: widget completo, cache e stati di errore | #1, #2 (chiuse) | completata il 19/12/2026; evidenze in `docs/fase-4-report.md` |
| 3 | #22 (chiusa) | Fase 3: temperatura CPU con ACL PawnIO ristretta al service account | #20 (chiusa), #3 (chiusa) | completata e verificata sul target il 19/12/2026 con conferma esplicita dell’utente; evidenze in `docs/fase-3-pawnio-acl-report.md` |
| 4 | #23 (chiusa) | Fase 3: setup guidato host/CA, script Pi e verifica post-installazione | #20 (chiusa) | completata e verificata il 19/12/2026 (PR #32); evidenze in `docs/fase-3-setup-report.md` |
| 5 | #24 (chiusa) | Fase 4: onboarding, messaggi azionabili e variante Custom widget single-file | #21 (chiusa) | completata il 19/12/2026; evidenze in `docs/fase-4-onboarding-report.md` |
| 6 | #25 (chiusa) | Fase 5: guida utente passo-passo multi-dispositivo | #23 (chiusa), #24 | completata il 20/12/2026; guida in `docs/install.md`, da aggiornare con il wizard #39 e usare come copione in #26 |
| 7 | #39 (chiusa) | Fase 5: wizard Windows guidato per installazione host, CA sul Pi e scelta PawnIO | #20, #21, #22, #23, #24, #25 (chiuse) | completata e verificata il 20/12/2026 (PR #41); evidenze in `docs/fase-5-wizard-report.md`; scelta PawnIO con riferimenti e alternativa `cpu.temp: n/d` |
| 8 | #46 | Fase 4: rifacimento grafico/layout responsive del widget per ogni proporzione, comprese combinazioni estreme, con dimensioni consigliate e limiti se supportati | #21, #24, #39 (chiuse) | nuova issue richiesta dall’utente; blocca #26 e #27; mantiene stati, cache, polling e sicurezza invariati |
| 9 | #26 | Fase 5: validazione end-to-end su Pi e rete reale; percorso utente da zero con wizard #39 (con e senza PawnIO), Custom widget e layout responsive #46; libreria di terze parti rinviata a #29 | #20, #21, #22, #23 (chiuse), #24, #25, #39, #46 | chiude la Fase 5 e sblocca #27 |
| 10 | #27 | Fase 6: documentazione finale e pacchetto privato con wizard #39 | #26, #25, #39, #46; a valle di #20, #21, #22, #23, #24 | repository ancora privato |
| 11 | #28 | Fase 6: traduzione in inglese di tutta la documentazione | #3, #20, #21, #22, #23, #24, #25, #26, #27, #39, #46 | ultimo passo della Fase 6 prima della pubblicazione |
| 12 | #37 | Fase 6: rinnovare il README con la skill `beautify-github-readme` | #25, #26, #27, #28, #39, #46 | follow-up dopo #28 e prima di #29; repository ancora privato |
| 13 | #29 | Dopo approvazione: repository pubblico, verifica installazione dalla libreria di terze parti e, solo con approvazione esplicita, PR al catalogo ufficiale | #27, #28, #37 e approvazione esplicita dell’utente | non avviare senza consenso |

La release include sorgenti, ZIP dell’host, wizard Windows guidato (#39), versione, SHA-256, avvisi LHM, riferimenti PawnIO e documentazione del certificato, del firewall, del driver e degli aggiornamenti. Il checksum rileva corruzioni ma non sostituisce la fiducia nella provenienza. Nessun aggiornamento automatico e nessun rilascio o PR al catalogo ufficiale senza approvazione; nessun artefatto PawnIO nel pacchetto senza verifica di licenza e ridistribuzione.

**Lingua della documentazione:** durante lo sviluppo la documentazione resta in italiano. Prima di chiudere il progetto, come ultimo passo della Fase 6 e prima di rendere pubblico il repository, tutta la documentazione (`README.md`, `docs/*` inclusa la guida utente `docs/install.md`, `PIANO_PC_STATS.md`, `AGENTS.md`) viene tradotta in inglese nella issue #28, mantenendo invariati identificatori, percorsi, comandi, codici `issues` e contratti JSON. La traduzione non introduce modifiche funzionali a host, widget, tool o workflow e deve precedere la pubblicazione e la verifica della libreria di terze parti (#29).

| Fase | Attività | Stima |
|---|---|---:|
| 0 | Sensori, account minimo, TLS e firewall su PC/Pi reali. Esito 18/12/2026: GO con riserva #22; riserva chiusa il 19/12/2026 con ACL PawnIO dedicata verificata sul target | 2–4 h |
| 1 | Contratto API, fake host HTTPS, scheletro widget e test parser | 3–5 h |
| 2 | Core host, campionamento, GPU/PDH e test | 1–2 giorni |
| 3 | Servizio, certificati, installer/uninstaller e firewall (#20, completata il 19/12/2026); setup guidato host/CA e script Pi (#23, completata il 19/12/2026); ACL PawnIO per temperatura CPU (#22, completata e verificata il 19/12/2026) | 1 giorno base + follow-up #23 e #22 (chiusi) |
| 4 | UI, cache, stati di errore, onboarding, layout responsive e compatibilità Custom widget (#21, #24, #46); test HomeCanvas, screenshot e controlli catalogo | 0,5–1 giorno + follow-up #24 e #46 |
| 5 | Guida utente passo-passo multi-dispositivo (#25), wizard Windows guidato (#39), prova sul Pi, sleep/wake e durata (#26) | 2–4 h più soak, oltre alla scrittura/verifica della guida e del wizard |
| 6 | README, guida utente, wizard e pacchetto privato, verifica finale (#27); traduzione in inglese della documentazione (#28) e README curato (#37) prima di chiudere il progetto. Dopo approvazione esplicita: repository pubblico, verifica installazione dalla libreria di terze parti (#29) e PR al catalogo ufficiale | 2–4 h (+ 1–2 h traduzione) + verifica post-approvazione |

**Stima realistica:** circa 3–5 giorni di lavoro effettivo, oltre alla prova di durata, alla scrittura/verifica della guida utente e ai tempi di verifica sul PC/Pi. La Fase 0 è la prima attività: se il trust TLS standard del Pi non funziona o il widget non supera i controlli HomeCanvas, il progetto si ferma per rivedere la soluzione prima di investire nel servizio completo. Se la temperatura CPU non è disponibile con i privilegi minimi, il progetto si ferma in attesa della decisione dell'utente; non si procede automaticamente con una metrica mancante o con privilegi maggiori (decisione presa il 18/12/2026: differimento tracciato nella issue #22, opzione B). `PFMonitor` resta privato e con layout monorepo per tutta l’implementazione; solo al termine, dopo approvazione esplicita dell’utente, verrà reso pubblico e verrà aperta la PR per il catalogo ufficiale HomeCanvas. La verifica dell’installazione dalla libreria di terze parti richiede indice pubblico e avviene in #29.
