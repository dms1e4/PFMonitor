# Report Fase 4 — widget HomeCanvas “PC stats” (#21)

- **Data:** 19/12/2026
- **Issue:** #21 — `Fase 4: widget completo, cache e stati di errore`
- **Branch:** `fase-4/widget-homecanvas`
- **Stato:** implementazione e test automatici completati sul checkout `app-ref` fissato; onboarding, messaggi azionabili e variante Custom widget single-file completati nella issue #24 (`docs/fase-4-onboarding-report.md`).
- **Ambito:** add-on `dms1e4_pc_stats` completo (descriptor, opzioni, client HTTPS, polling solo da visibile, cache LRU, stati distinti, layout 2×2/3×2/4×3, test fake host HTTPS e screenshot). Nessuna modifica a host, firewall, PawnIO/HVCI o visibilità del repository.

## 1. Cosa è stato implementato

- **Descriptor e opzioni:** nome “PC stats”, icona 🖥️, categoria Home lab, permesso `network`, default 3×3, minimo 2×2, `fitsItself: true`, `minApp: 2.1.1` (app testata 2.1.1+14). Opzioni `address`, `name`, `refresh` (2/3/5/10 s, default 2) e `token` (`OptionKind.secret`, vuoto se non richiesto).
- **Indirizzo:** solo HTTPS verso IPv4 privato (RFC1918 o loopback per il fake host locale) con porta esplicita valida; rifiutati HTTP, hostname, IP pubblici, credenziali, percorsi, query, frammenti e porte non valide.
- **Client HTTP:** `httpClient()` di HomeCanvas con timeout connessione 2 s, risposta 4 s e `followRedirects: false`; percorso fisso `GET /v1/stats`; Bearer token solo se l’opzione non è vuota; nessun log del token; chiusura del client creato internamente.
- **Polling:** nessuna richiesta in `build`; timer gestito con `PauseWhenHidden`/`ShownTimers`; richieste sospese quando il tile è nascosto e fetch immediato alla riapparizione o al cambio di indirizzo/token.
- **Cache:** cache in memoria LRU condivisa, fino a 16 destinazioni, chiave sul solo indirizzo normalizzato (nessun token in cache). L’ultimo dato valido resta fresco per 30 s; oltre tale soglia è mostrato attenuato (opacità 0,55) con età esplicita (“Ultimo dato: N s fa”), senza essere presentato come aggiornato. Un errore non elimina l’ultimo dato valido.
- **Stati distinti:** configurazione mancante, indirizzo non valido, lettura iniziale, dati validi, metrica assente (`n/d`), errore TLS, host non raggiungibile/timeout, errore di autenticazione `401`, risposta inattesa, schema non supportato e risposta non valida. Le soglie colore usano `StatusColours` del tema HomeCanvas e distinguono core e hotspot (75/85 °C contro 90/100 °C).
- **Layout:** adattivo per 2×2, 3×2 e 4×3 nel tema Glass, con nomi troncati, `FittedBox` e attenuazione dei dati vecchi; nessun overflow anche con testo ingrandito.
- **Screenshot:** rigenerato con `tool/addon_shots_test.dart` di HomeCanvas dai soli `preview` dichiarati nel widget (960×600 PNG, 29.506 byte), senza indirizzi, nomi reali o token.

## 2. Test aggiunti

- `test/dms1e4_pc_stats_test.dart`: descriptor e opzioni, validazione indirizzo, client HomeCanvas (timeout 2/4 s, redirect disabilitati, percorso fisso, Bearer opzionale), classificazione errori, soglie core/hotspot, formattazione età, cache LRU 16 destinazioni e freschezza 30 s, stati del tile, polling solo visibile e ripresa immediata, rispetto di `refresh`, metrica assente, errore che conserva l’ultimo dato valido e recupero, attenuazione con età, cache tra tile, cambio destinazione, token mai mostrato, layout 2×2/3×2/4×3 a scala testo 1,0/1,6/2,0 e banner errore a testo 2,0.
- `test/pc_stats_fake_host_test.dart`: test reali HTTPS contro `tools/fake_host.py` con certificati temporanei generati via OpenSSL (fuori dal repository, rimossi a fine test): risposta completa, `null`, `cpu_temp_unavailable`, JSON invalido, schema sconosciuto, timeout di risposta, CA non attendibile, host offline, token valido/errato/mancante, recupero, cache e limiti LRU. Il token usato nei test è un valore fittizio creato solo per il fake host, mai stampato né presente in screenshot o repository.
- `test/pc_stats_api_test.dart`: test del parser del contratto già presenti, invariati.

## 3. Verifiche eseguite

Ambiente locale Windows: Flutter 3.47.7 (Dart 3.13.5), HomeCanvas all’`app-ref` `9e3b4403e61d722f379c78db761808f8e75b4a03` (2.1.1+14), Python 3.13.17 e OpenSSL per il fake host.

| Verifica | Esito |
|---|---|
| `dart format` sui file del widget | ok |
| `flutter analyze --no-pub --no-fatal-infos --no-fatal-warnings lib/dashboard/widgets/custom test/addons` | **No issues found** |
| `flutter test --no-pub test/addons test/editor_schema_test.dart` | **62 test superati** (2 test `editor_schema_test` saltati dal controllo HomeCanvas perché nel checkout locale non sono presenti gli altri add-on del catalogo) |
| `python3 tools/catalogue.py check` | **Nothing to put right**; unico avviso atteso: permesso `network` usato |
| `python3 tools/catalogue.py check --app <HomeCanvas app-ref>` | **Nothing to put right** |
| `python3 tools/test_catalogue.py` | **20 test superati** |
| `python3 tools/test_fake_host.py` | **8 test superati** |
| `tool/addon_shots_test.dart` con `ADDON_SHOTS=dms1e4_pc_stats` | screenshot rigenerato (960×600) |

## 4. Note e follow-up

- **#24:** completata il 19/12/2026: messaggi azionabili/onboarding, nota `cpu_temp_unavailable`, verifica manuale `/v1/health` e variante single-file Custom widgets verificata su `app-ref` (`docs/fase-4-onboarding-report.md`).
- **#26:** verifica end-to-end sul Pi e sulla rete reale del widget buildato in HomeCanvas.
- **#22:** la temperatura CPU resta `null` con `cpu_temp_unavailable` finché non sarà chiusa con l’ACL PawnIO dedicata e conferma esplicita dell’utente; il widget mostra `n/d` senza falsi allarmi.
- Il repository resta privato; nessuna release, modifica di visibilità o PR al catalogo HomeCanvas.
