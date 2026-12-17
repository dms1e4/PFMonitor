# Agent guidance

- `PIANO_PC_STATS.md` è il piano di riferimento. Il repository è ancora in fase di pianificazione: non inventare comandi di build o test finché i progetti e le relative configurazioni non esistono.
- Considera la Fase 0 un gate obbligatorio. Prima di implementare oltre, verifica sul PC Windows e sul Raspberry Pi reali: lettura delle metriche con privilegi minimi, TLS con verifica standard, isolamento del firewall e raggiungibilità solo dall’IP del pannello.
- Se la temperatura CPU non è leggibile con i privilegi minimi, fermati e chiedi una decisione all’utente. Non omettere la metrica, elevare il servizio o installare PawnIO senza consenso esplicito.
- Non introdurre fallback HTTP, bypass della verifica TLS, regole firewall aperte alla subnet, port forwarding o `LocalSystem` come soluzione automatica. Non disabilitare HVCI o la blocklist dei driver.
- Il servizio espone solo `GET /v1/stats` e `GET /v1/health`; niente controllo remoto, cloud o storico. Il widget usa il client HTTP di HomeCanvas, non effettua richieste in `build`, disabilita i redirect e interroga solo quando è visibile.
- Il token del widget è mascherato nell’editor ma salvato in chiaro da HomeCanvas: non inserirlo in log, screenshot, test registrati o repository. Non committare nemmeno chiavi private o altri segreti.
- Questo repository GitHub (`PFMonitor`) resta privato durante l’implementazione e usa un layout monorepo. Solo al termine, dopo approvazione esplicita dell’utente, verrà reso pubblico e verrà aperta una PR per integrare il widget nel catalogo ufficiale HomeCanvas. Fino ad allora niente cambio di visibilità, release pubbliche o PR al catalogo.
- Procedere per branch dedicati creati da `main` aggiornato e PR verso `main` (`Refs #N`, `Closes #N` solo a fase completa); fare merge solo con criteri soddisfatti e check CI richiesti verdi, senza bypassare i gate.
