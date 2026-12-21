# Avvisi e licenze di terze parti — PFMonitor 0.1.0

Questo documento accompagna il pacchetto privato PFMonitor (`PFMonitor-0.1.0-private.zip`)
e descrive i componenti di terze parti distribuiti o referenziati. I testi completi delle
licenze sono nella cartella `licenses/` del pacchetto.

Il pacchetto **non contiene** PawnIO né binari di PawnIO, non contiene token, password,
chiavi private o certificati generati durante l'installazione. Non contiene aggiornamenti
automatici: ogni nuova versione va fornita e verificata come nuovo pacchetto.

## 1. Componenti inclusi nell'host Windows (`HomeCanvasPcStats.exe`)

`HomeCanvasPcStats.exe` è un eseguibile self-contained single-file `win-x64` che incorpora
il runtime .NET 10 e le librerie seguenti (DLL non modificate dai sorgenti del pacchetto):

| Componente | Versione | Licenza | Progetto / sorgente | Testo licenza |
|---|---:|---|---|---|
| LibreHardwareMonitorLib | 0.9.6 | MPL-2.0 | <https://github.com/LibreHardwareMonitor/LibreHardwareMonitor> (commit `3d331e3370efb858411f19511373eff65a218701`) | `licenses/MPL-2.0.txt` |
| BlackSharp.Core | 1.0.7 | MPL-2.0 | <https://github.com/Blacktempel/BlackSharp> | `licenses/MPL-2.0.txt` |
| DiskInfoToolkit | 1.1.2 | MPL-2.0 | <https://github.com/Blacktempel/DiskInfoToolkit> | `licenses/MPL-2.0.txt` |
| RAMSPDToolkit-NDD | 1.4.2 | MPL-2.0 | <https://github.com/Blacktempel/RAMSPDToolkit> | `licenses/MPL-2.0.txt` |
| HidSharp | 2.6.4 | Apache-2.0 | <https://software.seekye.com/hidsharp> | `licenses/HidSharp-LICENSE.txt` |
| Mono.Posix.NETStandard | 1.0.0 | MIT / BSD (Mono) | <https://github.com/mono/mono> | `licenses/Mono.Posix.NETStandard-LICENSE.txt` |
| System.Diagnostics.PerformanceCounter | 10.0.16 | MIT | <https://dot.net/> | `licenses/MIT.txt` |
| System.ServiceProcess.ServiceController | 10.0.16 | MIT | <https://dot.net/> | `licenses/MIT.txt` |
| System.Management | 10.0.2 | MIT | <https://dot.net/> | `licenses/MIT.txt` |
| System.IO.Ports | 10.0.3 | MIT | <https://dot.net/> | `licenses/MIT.txt` |
| System.Configuration.ConfigurationManager | 10.0.16 | MIT | <https://dot.net/> | `licenses/MIT.txt` |
| System.Diagnostics.EventLog | 10.0.16 | MIT | <https://dot.net/> | `licenses/MIT.txt` |
| System.CodeDom | 10.0.2 | MIT | <https://dot.net/> | `licenses/MIT.txt` |
| System.Security.Cryptography.ProtectedData | 10.0.16 | MIT | <https://dot.net/> | `licenses/MIT.txt` |
| System.IO.FileSystem.AccessControl | 5.0.0 | MIT | <https://github.com/dotnet/runtime> | `licenses/MIT.txt` |
| Runtime .NET 10 (self-contained) | 10.x | MIT | <https://github.com/dotnet/runtime> | `licenses/MIT.txt` |

Note:

- **LibreHardwareMonitorLib 0.9.6** è distribuita con licenza MPL-2.0; il codice sorgente
  del componente è disponibile nel repository ufficiale al commit indicato. Il pacchetto
  include il sorgente del wrapper PFMonitor (`host/HomeCanvasPcStats/` e
  `host/HomeCanvasPcStats.Core/`), non il sorgente di LibreHardwareMonitor.
- Le versioni dei pacchetti sono fissate in `host/HomeCanvasPcStats/HomeCanvasPcStats.csproj`;
  non vengono usate wildcard.
- Il runtime .NET e il supporto Windows Forms sono inclusi anche nel wizard
  `PFMonitor.Setup.exe` con licenza MIT (`licenses/MIT.txt`).

## 2. Componenti inclusi nel wizard Windows (`PFMonitor.Setup.exe`)

`PFMonitor.Setup.exe` è un eseguibile self-contained single-file `win-x64` basato su .NET 10
e Windows Forms. Non referenzia pacchetti NuGet aggiuntivi oltre al runtime .NET condiviso
con l'host; si applica `licenses/MIT.txt` per il runtime .NET.

## 3. Componenti derivati da HomeCanvas-Widgets

`tools/`, `templates/` e i file di supporto della libreria HomeCanvas derivano da
[HomeCanvas-Widgets](https://github.com/vwillcox/HomeCanvas-Widgets), licenza MIT
(Copyright (c) 2026 Vincent Willcox), testo in `licenses/HomeCanvas-Widgets-LICENSE.txt`.
Il widget `dms1e4_pc_stats` e la guida utente sono di questo progetto.

## 4. PawnIO — NON incluso nel pacchetto

**PawnIO non è incluso nel pacchetto** (nessun `PawnIO_setup.exe`, nessun driver, nessuna
DLL PawnIO). La licenza e la ridistribuzione dell'artefatto ufficiale non sono state
verificate e approvate per l'inclusione; il pacchetto contiene solo dati di riferimento e
collegamenti ufficiali.

- Repository ufficiale: <https://github.com/namazso/PawnIO>
- Wiki LibreHardwareMonitor — PawnIO: <https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/wiki/PawnIO>
- Dati verificati in Fase 0 (issue #22, #26, #39): versione **PawnIO 2.2.0**, installer
  ufficiale `PawnIO_setup.exe`, SHA-256
  `1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032`, versione file
  `2.2.0.0`, firma Authenticode valida del firmatario `namazso.eu`. Per una versione
  diversa serve una nuova verifica.

L'installazione di PawnIO è separata, richiede consenso esplicito dell'utente e verifica
di hash/versione/firma (wizard #39). Senza PawnIO il servizio funziona con privilegi
minimi e restituisce `cpu.temp: null` con `cpu_temp_unavailable`; il widget mostra `n/d`
per la temperatura CPU. La deroga ACL al solo device `ROOT\PAWNIO\0000` per il service
account virtuale è applicata da `install.ps1` e ripristinata da `uninstall.ps1`; il
pacchetto non modifica HVCI né la blocklist dei driver.

## 5. Strumenti di confronto non inclusi

HWiNFO, Task Manager e altri strumenti citati nella documentazione sono usati solo per
confronto e verifica manuale; non sono inclusi nel pacchetto e non sono necessari al
funzionamento.

## 6. Come segnalare problemi

Repository privato `dms1e4/PFMonitor`: usare le issue del repository. Non allegare token,
password, chiavi private, certificati privati o screenshot con segreti.
