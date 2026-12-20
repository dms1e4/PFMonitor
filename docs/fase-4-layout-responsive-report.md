# Report Fase 4 — layout responsive e rifacimento grafico del widget (#46)

- **Data:** 20/12/2026
- **Issue:** #46 — `Fase 4: rifacimento grafico/layout responsive del widget per ogni proporzione`
- **Branch:** `fase-4/layout-responsive-widget`
- **PR:** #48 — check CI verdi (`Safety and tools`, `Core tests (Ubuntu)`, `Host build and tests (Windows)`, `Widget compatibility (HomeCanvas app-ref)`)
- **Stato:** implementazione, test automatici, export single-file, screenshot, documentazione e **verifica visiva manuale sul Raspberry Pi reale completata con esito positivo** (confermata dall’utente il 20/12/2026). Issue #46 chiusa con PR #48 e CI verde.
- **Ambito:** layout e presentazione del solo widget `dms1e4_pc_stats` (+ export single-file derivato, test, screenshot e documentazione). Nessuna modifica a host, API, payload, token, TLS, rete, firewall, permessi, cache, polling o sicurezza; nessuna nuova dipendenza, font o asset.

## 1. Verifica del contratto HomeCanvas sull’`app-ref` fissato

Verificato il checkout HomeCanvas al commit `9e3b4403e61d722f379c78db761808f8e75b4a03` (2.1.1+14), file `lib/dashboard/widget_registry.dart`, `lib/dashboard/dashboard_model.dart`, `lib/screens/dashboard_screen.dart` e `assets/dashboard/editor.html`:

- `DashboardWidgetType` espone `defaultWidth`, `defaultHeight`, `minWidth`, `minHeight` e `fitsItself`; **non** esistono `maxWidth`, `maxHeight`, proporzione massima o altri vincoli di dimensione massima.
- La griglia `DashboardGrid` è fissa a **12 colonne × 8 righe**. `DashboardWidgetConfig.fromJson` limita `width` a `1..12` e `height` a `1..8`; l’editor (`editor.html`) limita il ridimensionamento ai minimi del tipo (`minWidth`/`minHeight`) e ai bordi della griglia (`columns - x`, `rows - y`).
- `DashboardTile` calcola `contentScale` (clamp `0.45..1.0`) solo per i widget senza `fitsItself`; con `fitsItself: true` il fattore di riduzione del tile resta `1.0`, il padding del frame è `16 * fit` e il `textScaler` applicato è `media.textScaler * config.fontScale` (`fontScale` limitato a `0.5..2.5`).
- **Conseguenza:** non è possibile impostare limiti massimi o di proporzione dal solo `addon.json`/`DashboardWidgetType` senza modificare HomeCanvas e forzare l’`app-ref` (escluso dai vincoli). Il widget mantiene quindi `minWidth: 2`, `minHeight: 2`, default 3×3 e `fitsItself: true`, e compensa con il layout adattivo fino alle combinazioni estreme raggiungibili nella griglia 12×8 (es. 12×2, 2×8, 12×8). I tile già configurati non cambiano identificatore, tipo o opzioni.

## 2. Proposta grafica/di layout applicata

Nessun nuovo asset, font o dipendenza; nessun limite invasivo. Proposta recepita dal piano della issue e dal testo dell’utente:

- **Orientamento per proporzione:** nei tile larghi/bassi (`innerWidth / innerHeight >= 1.22`) CPU e GPU sono affiancate in due colonne; in quadrati/verticali restano impilate. Il rapporto è calcolato sulle `constraints` reali dopo il padding, non su dimensioni discrete.
- **Header adattivo:** riga singola con titolo ellissato e età leggibile nei tile larghi o bassi; due righe (titolo, età) nei tile stretti/alto con altezza sufficiente, con fallback automatico e limite d’altezza per non sottrarre spazio alle metriche.
- **Footer adattivo:** errore e nota `cpu_temp_unavailable` su una o più righe in base a spazio/proporzione, con tooltip sul testo completo; nei tile estremamente compatti restano su una riga con ellissi e tooltip per non comprimere percentuali e temperature.
- **Card metriche:** tipografia misurata con `TextPainter` sul testo reale; percentuali e temperature non vengono mai ellissate né ridotte da un `FittedBox` sull’intera card. Nomi lunghi vanno a capo (card alte) o sono troncati con ellissi e `Semantics`/tooltip; la barra di utilizzo sfrutta la larghezza disponibile.
- **Dimensioni minime leggibili:** valori principali (percentuali/temperature) con resa minima di 18 px logici, testi secondari (label, età, footer, messaggi) minimi 10,5 px; il testo ingrandito dal sistema/HomeCanvas viene onorato fino a un limite di 1,6 dentro il tile per evitare overflow e perdita di gerarchia.
- **Stati di errore e caricamento:** vista messaggio rifatta senza `FittedBox` globale; layout a due colonne nei tile larghi/bassi e verticale compatto negli altri, con testo completo in tooltip, pulsante “Verifica connessione” e esito sempre azionabili/leggibili.
- **Dimensioni consigliate/limiti documentati:** 3×3 predefinita e consigliata; 3×2 e 4×3 alternative consigliate; 2×2 minima; comportamento per tile larghi/bassi e stretti/alto e limiti pratici documentati in `docs/install.md`, `README.md`, nel report e nei testi del widget (`description`, help di `name`).
- **Modifica delle dimensioni dalla dashboard web:** oltre a ridimensionare il tile trascinandone l’angolo nell’editor, **è consigliato cambiare la dimensione del testo (`Text size`) del tile dalla dashboard web** (editor del tile → pannello Widget → `Text size` → **Save to panel**). La regolazione va sempre fatta dalla dashboard web, non modificando a mano i file di configurazione sul Pi. Questo punto è riportato in `docs/install.md` (sezione 7.5/7.6), in `README.md` e va mantenuto chiaramente anche nel README rinnovato dalla issue #37.

## 3. Modifiche

- `widgets/dms1e4_pc_stats/dms1e4_pc_stats.dart`:
  - nuova misurazione del testo con `TextPainter` (`_pcStatsMeasure`), ricerca del corpo massimo che entra (`_pcStatsFitBase`), limite `pcStatsMaxTextScale = 1.6`, minimi `10.5/18 px`;
  - `_PcStatsDataView` con scelta layout orizzontale/verticale, header plan, footer plan e dimensione adattiva;
  - `_PcStatsMetricCard` senza `FittedBox`, con righe misurate, nome opzionale su 1-2 righe, progress bar e valori sempre interi;
  - `_Header`, `_PcStatsFooter`, `_ErrorLine`, `_NoticeLine`, `_PcStatsMessageView` riscritti con layout misurato e tooltip;
  - invariati costanti di stato/messaggi, client HTTPS 2/4 s, redirect disabilitati, cache LRU 16/30 s, polling solo da visibile, fetch solo al tocco per `/v1/health`, chiavi `pc_stats_*`;
  - aggiornati `description` e help di `name` con dimensioni consigliate/limiti.
- `widgets/dms1e4_pc_stats/addon.json`: versione portata a `0.4.0`; min/default/invariati.
- `exports/dms1e4_pc_stats_custom.dart`: rigenerato con `tools/export_custom_widget.py` (85.338 byte, SHA-256 `193F0D0BA774016C0A9C5AD95D7C232257007B542BFA8363E32267783B143E4D`).
- `widgets/dms1e4_pc_stats/test/dms1e4_pc_stats_test.dart`: nuovi test su proporzioni estreme, testo ingrandito, nomi lunghi, tutti gli stati, verifica connessione e disposizione affiancata/impilata; aggiornati controlli su descrizione/help.
- `widgets/dms1e4_pc_stats/screenshot.png`: rigenerato con `tool/addon_shots_test.dart` dai soli `preview`; invariato byte per byte (960×600, 29.506 byte, SHA-256 `C460C7FA65A9BA4F973ED13FE483742C205EF72854011CD3DC5938FF5A2C4B0E`).
- `docs/install.md`: sezione 7.5 con tabella dimensioni consigliate/comportamento, limiti HomeCanvas verificati, testo ingrandito e indicazione di usare **Text size** dalla dashboard web oltre al ridimensionamento del tile; sezione 7.6 aggiornata; descrizione aggiornata; checklist di successo aggiornata.
- `README.md`, `AGENTS.md`, `PIANO_PC_STATS.md`: stato e riferimenti aggiornati (#46 chiusa, #26/#27 sbloccate); `README.md` con struttura, nuovo report e indicazione di **Text size** dalla dashboard web; in `PIANO_PC_STATS.md`/`AGENTS.md` la issue #37 (README con skill beautify) richiede esplicitamente di rendere chiaro questo punto.

## 4. Verifiche eseguite

Ambiente locale Windows: Flutter 3.47.7 (Dart 3.13.5), HomeCanvas all’`app-ref` `9e3b4403e61d722f379c78db761808f8e75b4a03` (2.1.1+14). Export single-file copiato in `HOMECANVAS_WIDGETS` e add-on canonico compilato insieme, come in CI.

| Verifica | Esito |
|---|---|
| `dart format` sui file modificati | **ok (0 modifiche)** |
| `flutter analyze --no-pub --no-fatal-infos --no-fatal-warnings lib/dashboard/widgets/custom test/addons` | **No issues found** |
| `flutter test --no-pub test/addons test/editor_schema_test.dart` | **97 test superati, 2 saltati** (i 2 test `editor_schema_test` del catalogo HomeCanvas restano saltati perché il checkout `app-ref` non contiene gli altri add-on del catalogo) |
| `test/dms1e4_pc_stats_test.dart` (incluso nel totale) | **64 test superati**; coprono 2×2/3×2/4×3, estremi 4×2/6×2/12×2/2×4/2×6/2×8/12×8, scala 1,0/1,6/2,0, nomi lunghi, tutti gli stati, stato vecchio attenuato 0,55, `n/d` + nota, verifica connessione, geometria affiancato/impilato e assenza di overflow |
| `test/pc_stats_fake_host_test.dart` (incluso) | **11 test superati** con fake host HTTPS reale (certificati temporanei via OpenSSL) |
| `python3 tools/export_custom_widget.py --check` (Python locale, `PYTHONUTF8=1`) | **Export corrente e valido (85.338 byte)** |
| `python3 tools/test_export_custom_widget.py` | **7 test superati** |
| `python3 tools/catalogue.py check` e `--app .app` | **Nothing to put right**; unico avviso noto: permesso `network` |
| `python3 tools/test_catalogue.py` | **20 test superati** |
| `tool/addon_shots_test.dart` con `ADDON_SHOTS=dms1e4_pc_stats` | screenshot rigenerato invariato (960×600, 29.506 byte, SHA-256 sopra) |
| Rendering locale di controllo (test temporaneo non committato, DPR 2) | ispezionati 3×3, 3×2, 4×3, 6×2, 2×6, 2×2 e 2×2 errore a testo 2,0: CPU/GPU affiancate nei larghi, impilate nei quadrati/alto, nessun ritaglio/overflow, percentuali e temperature visibili |
| Verifica visiva sul Raspberry Pi reale | **esito positivo**, confermata dall’utente il 20/12/2026 (layout responsive e leggibilità verificati sul pannello reale); indicazione operativa: per regolare le dimensioni usare il ridimensionamento del tile e/o **Text size** dalla dashboard web |
| CI PR #48 | **verde** (`Safety and tools`, `Core tests (Ubuntu)`, `Host build and tests (Windows)`, `Widget compatibility (HomeCanvas app-ref)`) |

- **Screenshot e segreti:** lo screenshot deriva solo dai `preview` del widget; nessun token, indirizzo reale, nome host o chiave privata è stato aggiunto a screenshot, test, export o repository. I test usano solo token fittizi già presenti.
- **Chiusura:** la verifica visiva sul Pi reale è stata completata con esito positivo; restano aperti #26–#29, #37, #42 e i follow-up #43–#45. La issue #37 (README con `beautify-github-readme`) deve mantenere chiaro che, per modificare le dimensioni del tile, oltre al ridimensionamento è consigliato cambiare **Text size** dalla dashboard web.
