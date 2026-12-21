# Pacchetto privato PFMonitor 0.1.0

Questo documento descrive il **pacchetto privato** preparato nella Fase 6 (issue #27) a
partire dal repository privato `dms1e4/PFMonitor`. Non è una release pubblica: il
repository resta privato e nessuna release, modifica di visibilità o PR al catalogo
HomeCanvas viene eseguita in questa fase (la pubblicazione è in #29 e la release GitHub in
#42, solo dopo approvazione esplicita dell'utente).

Il pacchetto contiene i sorgenti del monorepo, l'host Windows self-contained per
`win-x64`, il wizard Windows guidato (#39), lo ZIP self-contained dell'host, il widget
Custom single-file, la documentazione, versione, checksum, avvisi/licenze di terze parti e
i riferimenti a PawnIO. **Non contiene PawnIO** né token, chiavi private o certificati
generati durante l'installazione.

## 1. Nome, versione e contenuto

- **Archivio:** `PFMonitor-0.1.0-private.zip` (estratto in una cartella qualsiasi, ad
  esempio `C:\PFMonitor\PFMonitor-0.1.0` o direttamente `C:\PFMonitor`).
- **File di checksum dell'archivio:** `PFMonitor-0.1.0-private.zip.sha256` (formato
  `sha256sum`: `<sha256>  PFMonitor-0.1.0-private.zip`), prodotto accanto all'archivio.
- **Versione:** `VERSION` = `0.1.0`; host `HomeCanvasPcStats 0.1.0` (versione file
  `0.1.0.0`); wizard `PFMonitor.Setup.exe` (versione file `0.1.0.0`); widget
  `dms1e4_pc_stats` `0.4.0`; schema API `1`; HomeCanvas `app-ref`
  `9e3b4403e61d722f379c78db761808f8e75b4a03` (2.1.1+14).
- **Repository ancora privato:** l'archivio va ottenuto solo dal proprietario o dal
  checkout privato autorizzato; non esistono download pubblici né aggiornamenti
  automatici.

Struttura dopo l'estrazione (radice `PFMonitor-0.1.0/`):

```text
PFMonitor-0.1.0/
  VERSION                         # 0.1.0
  SHA256SUMS.txt                  # SHA-256 di tutti i file del pacchetto
  README.md
  THIRD-PARTY-NOTICES.md          # avvisi e licenze di terze parti, riferimenti PawnIO
  licenses/                       # testi completi MPL-2.0, MIT, Apache/HidSharp, Mono, HomeCanvas-Widgets
  docs/
    install.md                    # guida utente passo-passo multi-dispositivo
    api.md                        # contratto API schema 1
    package.md                    # questo documento
    fase-*.md                    # report delle fasi e evidenze sanificate
  host/
    install.ps1, uninstall.ps1
    InstallerCommon.ps1, InstallerCertificates.ps1, InstallerPawnio.ps1, InstallerVerify.ps1
    build.ps1, build-wizard.ps1
    HomeCanvasPcStats/ ...        # sorgenti e test dell'host e del Core
    PFMonitor.Setup/ ...          # sorgenti e test del wizard Windows guidato (#39)
    artifacts/
      publish/win-x64/HomeCanvasPcStats.exe
      publish/wizard-win-x64/PFMonitor.Setup.exe
      packages/HomeCanvasPcStats-0.1.0-win-x64.zip   # ZIP self-contained dell'host
  tools/
    install-panel-ca.sh           # installazione CA pubblica sul Pi (fine riga LF)
    build_package.py              # creazione/verifica del pacchetto
    verify-package.ps1            # verifica pacchetto estratto (versione, SHA-256, file)
    export_custom_widget.py, catalogue.py, fake_host.py, test ...
  widgets/dms1e4_pc_stats/        # add-on HomeCanvas canonico
  exports/dms1e4_pc_stats_custom.dart  # Custom widget single-file
  templates/, .github/, app-ref, .flutter-version, ...
```

**Esclusioni obbligatorie:** nessun `PawnIO_setup.exe` o altro binario PawnIO; nessun
`ca.key`, `server.key`, `server.crt`, `ca.crt`, `config.json`, `install.json`,
`token.json`, `bundle/`, `*.pfx`, `*.p12`, `*.pdb`, `bin/`, `obj/`, `.app/`, `.git/`,
credenziali, token, password o screenshot con segreti. Il controllo è automatico in
`tools/build_package.py` e in `tools/verify-package.ps1`.

## 2. Come viene creato (riproducibile)

Il pacchetto si costruisce solo quando esistono gli eseguibili pubblicati con i comandi
documentati (`host/build.ps1` e `host/build-wizard.ps1` richiedono Windows e .NET SDK 10):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File host\build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File host\build-wizard.ps1
python3 tools\build_package.py --out dist
```

`tools/build_package.py` (solo libreria standard Python 3 + git):

1. legge `VERSION` e verifica che le versioni dei progetti host e wizard coincidano;
2. copia solo i file **tracciati da git** (niente file locali non tracciati o sporchi);
3. aggiunge `HomeCanvasPcStats.exe`, `PFMonitor.Setup.exe` e crea lo ZIP self-contained
   `HomeCanvasPcStats-0.1.0-win-x64.zip` contenente `HomeCanvasPcStats.exe`;
4. rifiuta file vietati, chiavi/certificati PEM incorporati, CR in `install-panel-ca.sh`,
   PawnIO e file di build;
5. genera `SHA256SUMS.txt` per tutti i file del pacchetto;
6. crea l'archivio deterministico `dist\PFMonitor-0.1.0-private.zip` e il file
   `dist\PFMonitor-0.1.0-private.zip.sha256`, poi lo estrae in una cartella temporanea e lo
   verifica con la stessa procedura di `--verify`.

La CI (`.github/workflows/check.yml`) esegue `tools/test_build_package.py` nel job
`safety` e, nel job `host` su Windows, costruisce host e wizard, crea il pacchetto,
verifica checksum ed estrazione pulita con `tools/verify-package.ps1`.

Per verificare un archivio o una cartella già estratta:

```powershell
python3 tools\build_package.py --verify dist\PFMonitor-0.1.0-private.zip
python3 tools\build_package.py --verify C:\PFMonitor\PFMonitor-0.1.0
```

## 3. Verificare il pacchetto prima dell'installazione

### 3.1 Verifica dello SHA-256 dell'archivio scaricato/ricevuto

Confrontare l'impronta SHA-256 dell'archivio con il valore fornito dal proprietario del
pacchetto e con il file `.sha256` allegato (64 caratteri esadecimali, maiuscole/minuscole
indifferenti):

```powershell
Get-FileHash -Algorithm SHA256 .\PFMonitor-0.1.0-private.zip
Get-Content .\PFMonitor-0.1.0-private.zip.sha256
```

In alternativa, con `sha256sum`:

```bash
sha256sum -c PFMonitor-0.1.0-private.zip.sha256
```

Se i valori non coincidono, **non estrarre e non installare**: richiedere di nuovo il
pacchetto dalla fonte privata. Lo ZIP contiene comunque un `SHA256SUMS.txt` interno: la
sola verifica dell'hash interno non basta da sola a stabilire la provenienza (chi
modificasse lo ZIP potrebbe rigenerare anche il file interno); per questo va confrontato
prima l'hash dell'archivio con il valore pubblicato/fornito separatamente.

### 3.2 Verifica della cartella estratta

Dopo l'estrazione in una cartella nuova (ad esempio `C:\PFMonitor\PFMonitor-0.1.0`),
eseguire:

```powershell
cd C:\PFMonitor\PFMonitor-0.1.0
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\verify-package.ps1
```

Lo script (senza privilegi di amministratore, non modifica nulla) controlla `VERSION`,
`SHA256SUMS.txt` (tutti i file e assenza di file aggiunti/mancanti), presenza di host,
wizard, ZIP host, script, widget e licenze, assenza di PawnIO/segreti/file vietati, fine
riga LF di `tools\install-panel-ca.sh`, `HomeCanvasPcStats.exe --version`
(`HomeCanvasPcStats 0.1.0`), versione file del wizard (`0.1.0.0`) e coincidenza tra
`HomeCanvasPcStats.exe` e l'eseguibile nello ZIP self-contained. Stampa versione e SHA-256
di host, wizard e ZIP host; esito atteso:

```text
Versione: 0.1.0
Host HomeCanvasPcStats.exe: HomeCanvasPcStats 0.1.0; versione file 0.1.0.0; SHA-256 <impronta>
Wizard PFMonitor.Setup.exe: versione file 0.1.0.0; SHA-256 <impronta>
ZIP self-contained host SHA-256: <impronta>
File verificati: <numero>
OK: pacchetto PFMonitor 0.1.0 verificato.
```

In alternativa manuale si possono controllare i singoli hash con `Get-FileHash` e il
contenuto di `SHA256SUMS.txt` (formato `<sha256>  <percorso relativo>`); su Linux/Git Bash
`sha256sum -c SHA256SUMS.txt` eseguito dalla radice del pacchetto.

### 3.3 Cosa significa il checksum (e cosa non significa)

Il checksum **rileva corruzioni e modifiche rispetto al valore atteso**, ma **non
sostituisce la fiducia nella provenienza**: un hash fornisce garanzie solo se il valore di
riferimento è stato ottenuto da una fonte attendibile e separata (il proprietario del
pacchetto o un canale verificato). L'host e il wizard non sono firmati Authenticode da un
certificato del progetto; la fiducia si basa sulla provenienza privata del pacchetto e sul
confronto degli hash.

**Non esiste aggiornamento automatico:** l'host, il wizard e il servizio non scaricano
aggiornamenti e non contattano server remoti. Ogni nuova versione (correzioni, patch di
sicurezza del runtime .NET, aggiornamento di LibreHardwareMonitorLib) deve essere fornita
come nuovo pacchetto privato, verificata con il nuovo SHA-256 e installata con il wizard o
i comandi manuali documentati.

## 4. Installazione e ripristino

Procedura completa, verifiche e troubleshooting: [`docs/install.md`](install.md).

- **Percorso consigliato (lato PC):** wizard
  `host\artifacts\publish\wizard-win-x64\PFMonitor.Setup.exe` con UAC (sezione 2 di
  `docs/install.md`). Il wizard va avviato dalla cartella estratta del pacchetto: controlla
  prerequisiti, versione/SHA-256 host, rete `Private`, porta, scelta PawnIO esplicita
  (installazione separata con verifica hash/versione/firma oppure `cpu.temp` `n/d`), esegue
  `host\install.ps1`, guida la CA pubblica sul Pi via OpenSSH e offre manutenzione,
  disinstallazione e `-RemoveData`.
- **Fallback manuale:** sezioni 3–6 di `docs/install.md` (`host\install.ps1 -PanelIp ...
  -ListenAddress ... -PanelUser ... -GenerateToken`, comandi `scp`/`ssh` di
  `tools\install-panel-ca.sh`, `-Verify`).
- **Widget HomeCanvas:** sezione 7 di `docs/install.md` — Custom widget single-file
  `exports\dms1e4_pc_stats_custom.dart` con repository privato; libreria di terze parti
  `dms1e4/PFMonitor` solo dopo #29. Per regolare le dimensioni del tile, oltre al
  ridimensionamento, è consigliato usare **Text size** dalla dashboard web (editor del
  tile → pannello Widget → `Save to panel`).
- **Ripristino/ripristino da stato pulito:**
  1. estrarre il pacchetto in una cartella nuova e verificarlo (sezione 3);
  2. se l'host è ancora installato e funzionante senza modifiche ai dati, una
     reinstallazione/aggiornamento dal pacchetto senza `-GenerateToken` conserva CA,
     certificati e token esistenti; verificare con `install.ps1 -Verify`;
  3. se si riparte da zero o si è perso il PC: disinstallare l'eventuale host con
     `uninstall.ps1` (per rimuovere anche i dati, **irreversibile**, `-RemoveData`),
     eseguire il wizard (o i comandi manuali) dal pacchetto estratto, installare il nuovo
     `ca.crt` pubblico sul Pi e aggiornare `Address`/`Token` nel widget;
  4. se il PC è stato riavviato/formattato, verificare che la regola firewall e il servizio
     siano presenti con `install.ps1 -Verify -PanelIp <IP_PI>` e `Get-Service
     HomeCanvasPcStats`;
  5. dettagli completi, inclusi rimozione del widget, della CA dal Pi e disinstallazione di
     PawnIO separata, nella sezione 11 di `docs/install.md`.

## 5. Licenze, avvisi e PawnIO

- [`THIRD-PARTY-NOTICES.md`](../THIRD-PARTY-NOTICES.md): componenti inclusi
  (LibreHardwareMonitorLib `0.9.6` MPL-2.0 e dipendenze, runtime .NET MIT, HomeCanvas-Widgets
  MIT) e testi in `licenses/`.
- **PawnIO non è incluso nel pacchetto**: licenza e ridistribuzione dell'artefatto non sono
  state verificate/approvate. Restano solo i riferimenti ufficiali
  (<https://github.com/namazso/PawnIO> e
  <https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/wiki/PawnIO>) e i dati
  verificati di PawnIO 2.2.0 (SHA-256
  `1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032`, versione file
  `2.2.0.0`, firma Authenticode `namazso.eu`). L'utente può scegliere nel wizard se
  installare PawnIO separatamente con consenso e verifica oppure accettare `cpu.temp` `n/d`
  / `cpu_temp_unavailable`.
