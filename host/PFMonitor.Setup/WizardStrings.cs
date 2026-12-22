using PFMonitor.Setup.Core;

namespace PFMonitor.Setup;

/// <summary>
/// Testi dell'interfaccia del wizard centralizzati e pronti per la traduzione inglese (#28).
/// Le stringhe dinamiche che dipendono dallo stato sono costruite con i metodi di questa classe.
/// </summary>
internal static class WizardStrings
{
    public const string AppName = "PFMonitor Setup";
    public const string WindowTitle = "PFMonitor Setup — Wizard installazione PC stats (0.2.0)";
    public const string HeaderKicker = "PFMonitor Setup · Installazione guidata host Windows";

    public static readonly string[] StepLabels =
    {
        "Prerequisiti",
        "Configurazione",
        "PawnIO",
        "Installazione",
        "Impronta",
        "HomeCanvas",
        "Passi",
        "Manutenzione",
    };

    public static readonly string[] PageTitles =
    {
        "Benvenuto e prerequisiti",
        "Configurazione rete, IP e utente SSH",
        "Scelta PawnIO per la temperatura CPU",
        "Installa o aggiorna l'host Windows",
        "Impronta SHA-256 del certificato server del PC",
        "Verifica finale e configurazione HomeCanvas",
        "Passi HomeCanvas e riepilogo",
        "Manutenzione dell'host",
    };

    public static readonly string[] PageSubtitles =
    {
        "Controlla pacchetto, host, rete privata e stato attuale prima di iniziare.",
        "Inserisci IP del pannello, IP del PC, porta HTTPS e utente SSH; i campi sono validati come in install.ps1.",
        "Scegli in modo esplicito se installare PawnIO con verifica e consenso oppure continuare senza.",
        "Riepilogo senza segreti, installazione/aggiornamento, token monouso e verifica post-installazione.",
        "Copia l'impronta e seguici 3 passi semplici: il pinning TLS non richiede alcuna CA sul Raspberry Pi.",
        "Controlla Address, token e impronta, esegui la verifica finale e apri HomeCanvas.",
        "Spunta i passi completati, distingui obbligatori, consigliati e opzionali e copia il riepilogo senza token.",
        "Verifica, token, certificato, riavvio PawnIO/servizio e disinstallazione con conferma.",
    };

    public const string DialogCancel = "Annulla";
    public const string DialogClose = "Chiudi";
    public const string DialogDetailsAccessibleName = "Dettagli tecnici dell'operazione (nessun segreto)";

    // Pulsanti e azioni comuni.
    public const string Back = "Indietro";
    public const string Next = "Avanti";
    public const string NextMaintenance = "Manutenzione";
    public const string Close = "Chiudi";
    public const string CopyAddress = "Copia Address";
    public const string CopyToken = "Copia token";
    public const string CopyFingerprint = "Copia impronta";
    public const string Refresh = "Aggiorna";
    public const string OpenHomeCanvas = "Apri HomeCanvas";
    public const string RunVerify = "Esegui verifica (-Verify)";
    public const string RunInstall = "Installa / aggiorna host";
    public const string GoToMaintenance = "Manutenzione...";
    public const string CopySummary = "Copia riepilogo (senza token)";
    public const string RefreshPrereq = "Rileggi prerequisiti, rete e stato host";
    public const string RecheckNetwork = "Ricontrolla rete e porta";

    // Etichette comuni.
    public const string WhatToDoNow = "Cosa devi fare ora";
    public const string WhatToDoNowRequired = "Cosa devi fare ora — Obbligatorio";
    public const string BadgeAction = "Azione richiesta";
    public const string RequiredLegend = "* campo obbligatorio";
    public const string BadgeRequired = "Obbligatorio";
    public const string BadgeChoice = "Scelta richiesta";
    public const string BadgeRecommended = "Consigliato";
    public const string BadgeOptional = "Opzionale";
    public static string ActionHeadline(string badge) => $"{WhatToDoNow} — {badge}";
    public const string AddressLabel = "Address widget";
    public const string TokenLabel = "Token (mascherato)";
    public const string FingerprintOptionLabel = "Certificate fingerprint (SHA-256)";
    public const string TechnicalDetailsHeader = "Dettagli tecnici e log sanificato";
    public const string TechnicalDetailsAccessible = "Il token non viene mai mostrato nel log; contenuto sanificato.";

    // Stato servizio (header).
    public const string ServiceLabelRunning = "Servizio: In esecuzione";
    public const string ServiceLabelStopped = "Servizio: Fermo";
    public const string ServiceLabelNotInstalled = "Servizio: Non installato";
    public const string ServiceLabelPending = "Servizio: Avvio o stato in sospeso";
    public const string ServiceLabelUnavailable = "Servizio: Stato non disponibile";
    public const string ServicePillTip = "Stato del servizio HomeCanvasPcStats letto localmente sul PC (nessuna rete, nessun segreto).";

    // Pagina 1: Prerequisiti.
    public const string WelcomeIntro =
        "Questo wizard accompagna l'installazione e la manutenzione del lato PC di HomeCanvas \"PC stats\": servizio Windows, firewall ristretto all'IP esatto del Raspberry Pi, certificato server self-signed con impronta SHA-256 e token. " +
        "Riusa gli script già verificati del pacchetto (host\\install.ps1, Installer*.ps1, InstallerVerify.ps1, uninstall.ps1) senza allentare le regole di sicurezza. La dashboard HomeCanvas resta lo strumento per installare e configurare il widget.";
    public const string WelcomeAction =
        "Controlla i prerequisiti qui sotto, poi premi Avanti. Se manca un file obbligatorio, Avanti resta disabilitato e il messaggio indica cosa fare. " +
        "Il percorso è: prerequisiti, configurazione, scelta PawnIO, installazione/verifica, impronta del certificato, verifica finale/HomeCanvas, passi HomeCanvas e manutenzione.";

    public const string PrereqPackageOkTitle = "Pacchetto e script";
    public const string PrereqPackageOkDetail = "File obbligatori del pacchetto presenti (script PowerShell ed eseguibile host).";
    public const string PrereqPackageMissingTitle = "Pacchetto incompleto";
    public const string PrereqHostOkTitle = "Host pubblicato";
    public const string PrereqHostMissingTitle = "Host non trovato";
    public const string PrereqHostMissingDetail = "HomeCanvasPcStats.exe non trovato in host\\artifacts\\publish\\win-x64\\: eseguire host\\build.ps1 oppure usare il pacchetto completo.";
    public const string PrereqNetworkTitle = "Rete privata";
    public const string PrereqPawnIoTitle = "Device PawnIO (ROOT\\PAWNIO\\0000)";
    public const string PrereqPawnIoPresent = "Rilevato su questo PC: l'installer applica/verifica l'ACL ristretta a SYSTEM, Administrators e NT SERVICE\\HomeCanvasPcStats.";
    public const string PrereqPawnIoAbsent = "Non rilevato: la temperatura CPU resterà n/d con cpu_temp_unavailable finché non si sceglie di installare PawnIO con consenso e verifica.";
    public const string PrereqInstalledTitle = "Host già configurato";
    public const string PrereqNotInstalledTitle = "Host non ancora installato";
    public const string PrereqNotInstalledDetail = "Procedi con configurazione, scelta PawnIO e installazione guidata.";
    public const string PrereqMetadataUnreadableTitle = "Configurazione presente ma non leggibile";
    public const string PrereqMetadataUnreadableDetail = "install.json non è leggibile: eseguire l'installazione/aggiornamento o -Verify.";

    public static string PrereqHostOkDetail(string version, string sha)
        => $"HomeCanvasPcStats.exe pronto — versione {version}; SHA-256 {sha}. Confrontare l'hash con SHA256SUMS.txt/verify-package.ps1: nessun aggiornamento automatico.";

    public static string PrereqPackageMissingDetail(IEnumerable<string> files)
        => "File obbligatori mancanti: " + string.Join(", ", files) + ". Usare il pacchetto PFMonitor completo (release pubblica) oppure pubblicare l'host con host\\build.ps1.";

    public static string PrereqOptionalWarning(IEnumerable<string> files)
        => "File opzionale mancante: " + string.Join(", ", files) + ". Per il widget Custom single-file usare il pacchetto completo o rigenerarlo con python3 tools\\export_custom_widget.py.";

    public static string PrereqNetworkActive(int count)
        => count > 0
            ? $"{count} indirizzi IPv4 privati attivi rilevati. Il profilo di rete deve essere Private: se è Public, Configurazione mostra il comando Set-NetConnectionProfile da eseguire."
            : "Nessun indirizzo IPv4 privato attivo rilevato (10/8, 172.16/12 o 192.168/16): collegare il PC alla rete privata e rileggere.";

    public static string PrereqInstalledDetail(string panelIp, string listenAddress, int port, string panelUser, bool externalCertificate, string? fingerprint, string? expires)
    {
        var lines = new List<string>
        {
            $"Configurazione: https://{listenAddress}:{port}, IP pannello {panelIp}, utente SSH {panelUser} (solo pulizia manuale CA), certificato: {(externalCertificate ? "esterno" : "self-signed")}.",
        };
        lines.Add(fingerprint is null
            ? "Impronta SHA-256 non presente in install.json: eseguire l'installazione o -Verify per calcolarla."
            : $"Certificate fingerprint (SHA-256): {fingerprint}.");
        if (!string.IsNullOrWhiteSpace(expires))
            lines.Add("Scadenza certificato server: " + expires.Trim());
        return string.Join(Environment.NewLine, lines);
    }

    public static string QrRowTitle(string label, string value) => $"{label}: {value}";

    // Pagina 2: Configurazione.
    public const string ConfigAction = "Compila i campi obbligatori (*) e controlla l'esito del preflight. Il wizard non modifica il profilo di rete né il router.";
    public const string ConfigPanelIpLabel = "IP del pannello (Raspberry Pi) *";
    public const string ConfigPanelIpHint = "Solo IPv4 privato (10/8, 172.16/12 o 192.168/16). È l'unico IP autorizzato dal firewall del PC: mantenerlo stabile con prenotazione DHCP.";
    public const string ConfigPanelIpPlaceholder = "es. 192.168.1.221";
    public const string ConfigListenLabel = "IP del PC (ascolto del servizio) *";
    public const string ConfigListenHint = "Selezionare tra gli IP privati attivi rilevati (o digitare quello corretto). Se il profilo di rete non è Private, il wizard indica il comando per correggerlo.";
    public const string ConfigPanelUserLabel = "Utente SSH del Pi *";
    public const string ConfigPanelUserHint = "Solo lettere, cifre, punto, trattino o underscore (predefinito pi). Usato solo nel comando manuale di pulizia di una vecchia CA sul Pi (non necessario per il widget).";
    public const string ConfigPortLabel = "Porta HTTPS *";
    public const string ConfigPortHint = "Predefinita 8765. Se è occupata da un altro programma il wizard lo segnala: usare la stessa porta scelta nell'opzione Address del widget.";
    public const string ConfigTokenCheck = "Genera un nuovo token (mostrato una sola volta, mascherato, con pulsante di copia)";
    public const string ConfigTokenHintNew = "Verrà generato un nuovo token casuale (32 byte): mostrato una sola volta, mascherato, con pulsante di copia; nessuna scrittura in log, file o riepiloghi. Se esiste già un token, il precedente viene invalidato subito.";
    public const string ConfigTokenHintExisting = "Token esistente conservato e non ristampato: il widget continua a usare quello configurato. Per un nuovo token selezionare la casella oppure usare Manutenzione → Ruota token.";
    public const string ConfigTokenHintNone = "Nessun token verrà configurato: l'API richiederà solo HTTPS e firewall ristretto all'IP del Pi. Il token è opzionale ma consigliato come difesa aggiuntiva.";
    public const string ConfigNetworkTitle = "Reti private rilevate sul PC";
    public const string ConfigPreflightTitle = "Esito del controllo rete e porta";
    public const string ConfigPreflightOk = "Configurazione valida";
    public const string ConfigPreflightOkBody = "Il wizard può procedere con la scelta PawnIO e l'installazione.";
    public const string ConfigPreflightError = "Configurazione da correggere";
    public const string ConfigPreflightWarnings = "Avvisi:";
    public const string ConfigNetworkNone = "Nessun indirizzo IPv4 privato attivo rilevato (10/8, 172.16/12 o 192.168/16).";
    public const string ConfigNetworkMultipleHint = "Più indirizzi privati attivi: selezionare sopra l'IP del PC sulla stessa rete del pannello.";

    public static string ConfigNetworkLine(string ip, string alias, int index, string category, bool up)
        => $"- {ip} — {alias} (interfaccia {index}), profilo {category}, {(up ? "attiva" : "non attiva")}";

    // Pagina 3: PawnIO.
    public const string PawnIoAction = "Scegli una delle due opzioni: la scelta è esplicita e non blocca il wizard. Se scegli di installare PawnIO, hash, versione e firma vengono verificati e l'esecuzione richiede una conferma separata.";
    public const string PawnIoInstallChoiceTitle = "Installa PawnIO (per la temperatura CPU)";
    public const string PawnIoInstallChoiceSubtitle = "Driver di terze parti open source e firmato, usato da LibreHardwareMonitor. Richiede consenso esplicito, privilegi di amministratore e verifica dell'artefatto.";
    public const string PawnIoSkippedChoiceTitle = "Continua senza PawnIO";
    public const string PawnIoSkippedChoiceSubtitle = "cpu.temp resterà n/d con cpu_temp_unavailable finché PawnIO non verrà installato; il resto delle metriche funziona regolarmente.";
    public const string PawnIoReferencesTitle = "Riferimenti ufficiali";
    public const string PawnIoRepoLink = "Repository ufficiale PawnIO (GitHub)";
    public const string PawnIoWikiLink = "Wiki LibreHardwareMonitor — PawnIO";
    public const string PawnIoVerifiedTitle = "Dati verificati in Fase 0";
    public const string PawnIoDownloadButton = "Scarica installer ufficiale 2.2.0...";
    public const string PawnIoManualLabel = "Oppure seleziona un installer PawnIO_setup.exe 2.2.0 già scaricato dalla fonte ufficiale:";
    public const string PawnIoBrowse = "Sfoglia...";
    public const string PawnIoVerify = "Verifica artefatto";
    public const string PawnIoInstallButton = "Installa PawnIO (con conferma)...";
    public const string PawnIoDownloadIdle = "Download facoltativo: nessun download parte senza azione e conferma esplicita.";
    public const string PawnIoVerifyIdle = "Scarica l'installer ufficiale PawnIO_setup.exe 2.2.0 con 'Scarica installer ufficiale 2.2.0...' (solo dopo consenso esplicito) oppure seleziona un file già scaricato dalla fonte ufficiale e premi 'Verifica artefatto'. Il download non parte e il file non viene eseguito senza conferma.";
    public const string PawnIoInstallIdle = "Nessuna installazione PawnIO eseguita dal wizard.";
    public const string PawnIoInstallNeedVerify = "Scaricare o selezionare e verificare l'installer PawnIO ufficiale 2.2.0, poi confermare l'installazione.";
    public const string PawnIoVerifiedReady = "Artefatto verificato: pronto per l'installazione con conferma esplicita.";
    public const string PawnIoButtonVerifyFirst = "Verificare prima l'installer PawnIO: hash SHA-256, versione 2.2.0.0 e firma Authenticode namazso.eu devono corrispondere.";
    public const string PawnIoNoFileSelected = "Selezionare prima il file ufficiale PawnIO_setup.exe 2.2.0 con 'Sfoglia...' oppure usare 'Scarica installer ufficiale 2.2.0...' con consenso esplicito.";
    public const string PawnIoBrowseTitle = "Selezionare l'installer ufficiale PawnIO 2.2.0 (PawnIO_setup.exe)";
    public const string PawnIoBrowseFilter = "PawnIO_setup.exe|PawnIO_setup.exe|Eseguibili (*.exe)|*.exe|Tutti i file (*.*)|*.*";
    public const string PawnIoLocalSelected = "File locale selezionato: premere 'Verifica artefatto'.";
    public const string PawnIoDownloadBusy = "Download in corso...";
    public const string PawnIoDownloadConsentTitle = "Conferma download ufficiale PawnIO 2.2.0";
    public const string PawnIoInstallConfirmTitle = "Conferma installazione PawnIO";
    public const string PawnIoInstallConfirmHeadline = "Installare PawnIO 2.2.0?";
    public const string PawnIoInstallConfirmLabel = "Installa PawnIO";
    public const string PawnIoDevicePresentDetail = "Device PawnIO (ROOT\\PAWNIO\\0000) rilevato su questo PC. L'ACL viene applicata/verificata da install.ps1 (solo SYSTEM, Administrators e NT SERVICE\\HomeCanvasPcStats); se dopo l'installazione cpu.temp resta n/d, in Manutenzione è disponibile il riavvio di device e servizio oppure riavviare il PC. HVCI e blocklist driver non vengono modificati.";
    public const string PawnIoDeviceAbsentDetail = "Device PawnIO (ROOT\\PAWNIO\\0000) non rilevato. Senza PawnIO il widget mostra CPU %, GPU % e temperatura GPU, mentre cpu.temp resta n/d con cpu_temp_unavailable: non è un errore bloccante. PawnIO non viene scaricato né installato automaticamente.";
    public const string PawnIoDevicePresentSkippedNote = "Device PawnIO già rilevato su questo PC: scegliendo questa opzione non viene installato nulla; install.ps1 applicherà/verificherà comunque l'ACL ristretta al service account.";
    public const string PawnIoInstalledOkDetail = "PawnIO installato. L'ACL del device sarà applicata da install.ps1 al passaggio successivo.";
    public const string PawnIoInstalledNoDeviceDetail = "Installer PawnIO terminato con codice 0, ma device non ancora rilevato: riavviare il PC e verificare; install.ps1 segnalerà il device assente.";
    public const string PawnIoInstalledMissingTitle = "PawnIO";
    public const string PawnIoInstalledMissingMessage = "L'installer PawnIO è terminato con codice 0 ma il device ROOT\\PAWNIO\\0000 non è ancora rilevato. Riavviare il PC e verificare; install.ps1 segnalerà il device assente se manca.";
    public const string PawnIoDownloadFailedHeadline = "Download non riuscito";
    public const string PawnIoVerifyFailedHeadline = "Verifica non riuscita";
    public const string PawnIoCheckFailedTitle = "PawnIO";

    public static string PawnIoDownloadConsentText(string destinationPath)
        => PawnIoDownloadPolicy.BuildConsentText(destinationPath);

    public static string PawnIoInstallConfirmMessage(string path, string? sha256, string? version, string? signatureStatus, string? signer)
        => "PawnIO è un driver di terze parti open source e firmato, usato da LibreHardwareMonitor per la temperatura CPU. Non è un programma malevolo, ma l'esecuzione richiede il tuo consenso esplicito e privilegi di amministratore.\n\n" +
           "L'installer può mostrare una propria finestra. Il wizard non disabilita HVCI né la blocklist driver e non include l'artefatto nel pacchetto.";

    public static string PawnIoInstallConfirmDetails(string path, string? sha256, string? version, string? signatureStatus, string? signer)
        => $"File: {path}\nSHA-256: {sha256}\nVersione file: {version}\nFirma Authenticode: {signatureStatus} ({signer})";

    public static string PawnIoInstallFailedMessage(int exitCode)
        => $"Installazione PawnIO non completata (codice {exitCode}). È possibile scegliere 'Continua senza PawnIO' e riprovare più tardi: non è un errore bloccante.";

    public static string PawnIoDownloadErrorDetails(string problemText)
        => "Download non riuscito: il file NON verrà eseguito." + Environment.NewLine + "- " + problemText;

    public static string PawnIoDownloadInvalidMessage(string problems)
        => "Verifica non riuscita: il file scaricato è stato eliminato e NON verrà eseguito." + Environment.NewLine + "- " + problems;

    public static string PawnIoDownloadUnexpectedError(string message)
        => "Errore imprevisto durante il download: " + message + Environment.NewLine + "Riprovare oppure scaricare manualmente PawnIO 2.2.0 dalla fonte ufficiale e usare Sfoglia... / Verifica artefatto.";

    public static string PawnIoInstallFailedVerify(int exitCode)
        => $"Installazione PawnIO non completata (codice {exitCode}).";

    public static string PawnIoStatusChoice(string description) => "PawnIO: " + description;

    // Pagina 4: Installazione.
    public const string InstallAction = "Controlla il riepilogo senza segreti, premi 'Installa / aggiorna host' e conferma. A fine installazione il token nuovo compare una sola volta nel campo mascherato: copialo subito nel widget.";
    public const string InstallSummaryTitle = "Riepilogo operazione (senza token)";
    public const string InstallConfigInvalid = "Configurazione non valida: correggere IP del Pi, IP del PC, porta o utente SSH nella pagina Configurazione.";
    public const string InstallWidgetDataTitle = "Dati per il widget";
    public const string InstallResultsTitle = "Verifica post-installazione (leggibile)";
    public const string InstallLogTitle = "Output sanitizzato (il token non viene mai mostrato in questo riquadro)";
    public const string InstallNoSession = "Nessuna installazione eseguita in questa sessione: premere 'Installa / aggiorna host'.";
    public const string InstallExisting = "Host già configurato: è possibile eseguire la verifica, reinstallare/aggiornare oppure procedere.";
    public const string InstallBusy = "Installazione host in corso...";
    public const string InstallRunningVerify = "Verifica post-installazione in corso...";
    public const string InstallCompleted = "Installazione e verifica post-installazione completate: OK.";
    public const string InstallVerifyOk = "Verifica post-installazione completata: OK.";
    public const string InstallVerifyFailed = "Verifica non riuscita: vedere il riepilogo e il log sanificato.";
    public const string InstallFailedUnexpected = "Installazione non riuscita per un errore imprevisto: vedere il log sanificato.";
    public const string InstallVerifyUnexpected = "Verifica non riuscita per un errore imprevisto.";
    public const string InstallTokenAvailableHint = "Token disponibile solo in questa sessione, mascherato: premere 'Copia token' e incollarlo nel widget. Non viene salvato in log, file o riepiloghi.";
    public const string InstallTokenMissingHint = "Nessun token generato o ruotato in questa sessione: usare quello esistente oppure Manutenzione → Ruota token.";
    public const string InstallConfirmTitle = "Conferma installazione host";
    public const string InstallConfirmHeadline = "Procedere con l'installazione/aggiornamento dell'host?";
    public const string InstallConfirmLabel = "Installa host";
    public const string InstallConfirmMessage = "Verranno configurati servizio Windows con account NT SERVICE\\HomeCanvasPcStats, firewall ristretto all'IP esatto del Pi e profilo Private, certificato server self-signed con SAN IP e impronta SHA-256, eventuale token e verifica HTTPS con pinning TLS. PawnIO non viene installato da questo passaggio.";
    public const string InstallInvalidTitle = "Configurazione";
    public const string InstallPreflightTitle = "Configurazione";
    public const string InstallVerifyNoConfig = "Configurazione non valida: correggere i campi prima di eseguire la verifica.";
    public const string InstallVerifyTitle = "Verifica";
    public const string InstallTokenCopied = "Token copiato negli appunti (mascherato): incollarlo nel campo Token del widget e non salvarlo in file non sicuri.";
    public const string InstallAddressCopied = "Address copiato negli appunti.";
    public const string InstallFingerprintCopied = "Impronta SHA-256 del certificato copiata negli appunti: incollarla nell'opzione Certificate fingerprint (SHA-256) del tile.";
    public const string InstallFingerprintClipboard = "Impronta SHA-256 copiata negli appunti: incollarla nell'opzione Certificate fingerprint (SHA-256) del tile.";
    public const string InstallSummaryCopied = "Riepilogo copiato negli appunti (senza token).";
    public const string TokenNoneTitle = "Token";
    public const string TokenNoneMessage = "Nessun token disponibile in questa sessione: non è stato generato né ruotato un nuovo token. Usare quello configurato in precedenza oppure Manutenzione → Ruota token.";
    public const string ClipboardErrorTitle = "Appunti";
    public const string BrowserErrorTitle = "Browser";
    public const string UnexpectedErrorTitle = "PFMonitor Setup";
    public const string ConfigIncompleteMessage = "Configurazione non valida:\n";
    public const string OpenHomeCanvasMessage = "Installare prima l'host e completare la configurazione: l'indirizzo dell'editor HomeCanvas dipende dall'IP del pannello.";
    public const string OpenHomeCanvasTitle = "Apri HomeCanvas";
    public const string MainTitle = "Manutenzione";

    public static string InstallStatus(string status) => status;

    public static string InstallSummaryOperation(string panelIp, string listenAddress, int port, string panelUser, bool generateToken)
        => $"Operazione: host\\install.ps1 -PanelIp {panelIp} -ListenAddress {listenAddress} -Port {port} -PanelUser {panelUser}{(generateToken ? " -GenerateToken" : string.Empty)}";

    public static string InstallSummaryToken(bool newToken)
        => "Token: " + (newToken ? "nuovo token generato e mostrato una sola volta nel campo mascherato." : "token esistente conservato, nessun nuovo token mostrato.");

    public static string InstallSummaryPawnIo(string description) => "PawnIO: " + description + ".";

    public const string InstallSummaryChecks = "Verifica automatica di servizio, firewall ristretto all'IP esatto del Pi, ACL PawnIO, certificato server self-signed con impronta SHA-256 e GET /v1/health in HTTPS con pinning TLS.";

    public static string InstallConfirmDetails(string panelIp, string listenAddress, int port, string panelUser, bool generateToken, string pawnIoChoice)
        => $"IP pannello: {panelIp}\nIP PC (ascolto): {listenAddress}\nPorta: {port}\nUtente SSH Pi: {panelUser}\n" +
           $"Token: {(generateToken ? "nuovo token generato (mostrato una sola volta, mascherato)" : "token esistente conservato")}\nPawnIO: {pawnIoChoice}";

    public static string InstallProgressStatus(int exitCode, bool timedOut)
        => $"Installazione non riuscita (codice {exitCode}{(timedOut ? ", timeout" : string.Empty)}): correggere gli errori mostrati e riprovare.";

    public static string VerifyFailedStatus(string prefix, int exitCode, bool timedOut)
        => $"{prefix} (codice {exitCode}{(timedOut ? ", timeout" : string.Empty)}): vedere il riepilogo e il log sanificato.";

    public static string InstallExceptionLog(string message) => "ERRORE: eccezione durante l'installazione: " + message;
    public static string VerifyExceptionLog(string message) => "ERRORE: verifica non riuscita: " + message;
    public static string VerifyErrorLog(string message) => "ERRORE: " + message;

    public static string VerificationSummaryNone => "Nessuna verifica eseguita in questa sessione.";

    public static string VerificationHeader(string header, string arguments)
        => header + "host\\install.ps1 " + arguments;

    // Pagina 5: Impronta.
    public const string FingerprintWhyTitle = "Perché serve";
    public const string FingerprintWhyText = "Il widget accetta solo il certificato del PC che corrisponde a questa impronta (pinning TLS). Così il pannello si collega soltanto al tuo PC e non a un computer sconosciuto sulla stessa rete. L'impronta è pubblica: serve a riconoscere il certificato, non è una password. Non devi installare nessuna CA sul Raspberry Pi.";
    public const string FingerprintCardTitle = "La tua impronta (SHA-256)";
    public const string FingerprintCardSubtitle = "Questo è il valore da incollare nell'opzione Certificate fingerprint (SHA-256) del widget.";
    public const string FingerprintNoMetadata = "Installa prima l'host dalla pagina 'Installa o aggiorna l'host Windows': al termine qui troverai l'impronta del certificato del PC e i 3 passi semplici per usarla nel widget.";
    public const string FingerprintMissing = "Impronta non ancora disponibile: esegui 'Esegui verifica (-Verify)' oppure reinstalla/aggiorna l'host per calcolarla.";
    public const string FingerprintAction = "Copia l'impronta qui sotto e incollala nel widget HomeCanvas: è l'impronta del certificato di sicurezza del tuo PC. Non è un segreto e non devi installare nulla sul Raspberry Pi.";
    public static string FingerprintValidity(string expiresUtc) => $"Certificato self-signed del PC valido fino al {expiresUtc}.";
    public const string FingerprintValidityUnknown = "Certificato del PC presente; scadenza non disponibile.";
    public static string FingerprintExternalValidity(string expiresUtc) => $"Certificato server esterno valido fino al {expiresUtc}; sostituzione e rinnovo sono manuali.";
    public const string FingerprintStepsTitle = "Cosa devi fare (3 passi)";
    public const string FingerprintStep1Title = "Copia l'impronta";
    public const string FingerprintStep1Detail = "Premi il pulsante 'Copia impronta' qui sopra: l'impronta viene copiata negli appunti. Non è un segreto; serve a far riconoscere il tuo PC al pannello.";
    public const string FingerprintStep2Title = "Apri HomeCanvas";
    public static string FingerprintStep2Detail(string editorUrl) => $"Apri {editorUrl} dal browser di un PC o telefono collegato alla stessa rete privata e inserisci il codice temporaneo mostrato sul pannello. Puoi usare anche il pulsante 'Apri HomeCanvas'.";
    public const string FingerprintStep3Title = "Incolla l'impronta nel widget e salva";
    public static string FingerprintStep3Detail(string address) => $"Nel Dashboard scegli il tile PC stats e apri il Widget panel. Controlla che Address sia {address}, incolla l'impronta nel campo Certificate fingerprint (SHA-256) e premi Save to panel. Se l'host richiede un token, incolla anche il Token.";
    public const string FingerprintRenewNote = "Se rinnovi il certificato server o cambi l'IP del PC, l'impronta cambia: torna qui, copiala di nuovo e aggiorna il widget.";
    public const string FingerprintLegacyShow = "Pulizia di una vecchia CA sul Raspberry Pi (facoltativa)";
    public const string FingerprintLegacyHide = "Nascondi pulizia vecchia CA";
    public const string FingerprintLegacyAccessible = "Solo per installazioni precedenti: rimuove una CA pubblica non più necessaria; il comando non contiene segreti.";
    public const string FingerprintOpenPanelPrefix = "Apri HomeCanvas (http://";

    // Pagina 6: Verifica finale / HomeCanvas.
    public const string NextAction = "Controlla Address, token e impronta, esegui la verifica finale e apri HomeCanvas. Nella pagina successiva trovi la checklist dei passi e il riepilogo senza token.";
    public const string NextSummaryTitle = "Passi HomeCanvas e riepilogo";
    public const string NextVerifyTitle = "Verifica finale";
    public const string NextFinalVerifyDescription = "Esegui la verifica per controllare servizio, firewall, ACL PawnIO, certificato e /v1/health con TLS pinning. Puoi ripeterla quando vuoi.";
    public const string NextNoMetadata = "Completare prima l'installazione dell'host dalla pagina 'Installa o aggiorna l'host Windows': qui compariranno Address, l'impronta SHA-256 del certificato e la verifica finale; nella pagina successiva la checklist e il riepilogo senza segreti.";
    public const string NextNoConfig = "Nessuna configurazione disponibile: completare prima l'installazione.";
    public const string NextVerifyTitleDialog = "Verifica finale";

    // Pagina 7: Passi HomeCanvas e riepilogo.
    public const string StepsAction = "Segui i passi nell'ordine e spunta quelli completati: la spunta resta solo in questa sessione e non modifica HomeCanvas. I colori indicano l'importanza: rosso = obbligatorio, blu = consigliato, grigio = opzionale.";
    public const string StepsChecklistTitle = "Checklist dei passi HomeCanvas";
    public static string StepsProgress(int done, int total) => $"Passi completati: {done} di {total} (solo in questa sessione)";
    public const string StepDartTitle = "Attiva i widget Dart sul pannello";
    public const string StepDartDetail = "Sul pannello fisico tocca Settings (ingranaggio) → Display → Dashboard e attiva \"Widgets written in Dart\". L'editor nel browser non può attivarlo.";
    public const string StepOpenTitle = "Apri HomeCanvas e accedi";
    public static string StepOpenDetail(string editorUrl) => $"Apri {editorUrl} nel browser di un PC o telefono sulla stessa rete privata e inserisci il codice temporaneo mostrato sul pannello.";
    public const string StepInstallTitle = "Installa il widget PC stats";
    public const string StepInstallDetail = "Nel browser: Add-ons → Third-party libraries → dms1e4/PFMonitor → Add library → Download su PC stats. In alternativa, come fallback locale: Custom widgets → Upload a widget e carica exports/dms1e4_pc_stats_custom.dart.";
    public const string StepTileTitle = "Aggiungi il tile e inserisci i dati";
    public static string StepTileDetail(string address) => $"Nel Dashboard aggiungi una pagina di prova e scegli Home lab → PC stats. Nel Widget panel imposta Address = {address}, incolla in Certificate fingerprint (SHA-256) l'impronta copiata dalla pagina Impronta, inserisci il Token se richiesto e premi Save to panel.";
    public const string StepCheckTitle = "Controlla i valori sul pannello";
    public const string StepCheckDetail = "Verifica CPU %, GPU % e temperatura GPU. La temperatura CPU è numerica con PawnIO e ACL attiva; senza PawnIO mostra n/d con la nota \"CPU temperature unavailable\", senza falso allarme. Se con PawnIO resta n/d, in Manutenzione trovi Riavvia device PawnIO e servizio.";
    public const string StepCleanupTitle = "Pulizia facoltativa di una vecchia CA sul Pi";
    public const string StepCleanupDetail = "Solo se una versione precedente aveva installato una CA pubblica sul Raspberry Pi: il comando di pulizia è nella sezione richiudibile 'Pulizia vecchia CA' della pagina Impronta e in docs/install.md (sezioni 6.2/11.3).";
    public const string StepSummaryTitle = "Salva una copia del riepilogo senza token";
    public const string StepSummaryDetail = "Usa 'Copia riepilogo (senza token)' qui sotto per conservare i dati di configurazione. Il token non è incluso e non va salvato in file o chat non sicure.";
    public const string StepsSummaryCardTitle = "Riepilogo senza token";
    public const string StepsSummaryShow = "Mostra riepilogo completo senza token";
    public const string StepsSummaryHide = "Nascondi riepilogo completo senza token";
    public const string StepsSummaryAccessible = "Il token non è mai incluso nel riepilogo; contenuto sanificato.";
    public const string StepsNoMetadataSummary = "Completa prima l'installazione dell'host: il riepilogo senza token comparirà qui.";

    // Pagina 8: Manutenzione.
    public const string MaintAction = "Le azioni riusano host\\install.ps1, -Verify, host\\uninstall.ps1 e HomeCanvasPcStats.exe --rotate-token. Il token resta sempre mascherato e non viene scritto in log o file. Il rinnovo esplicito del certificato cambia l'impronta SHA-256 da aggiornare nel tile.";
    public const string MaintNotInstalled = "Host non installato o install.json assente: eseguire prima l'installazione guidata. Le azioni di manutenzione si abilitano dopo l'installazione.";
    public const string MaintVerify = "Verifica (-Verify)";
    public const string MaintRotateToken = "Ruota token (--rotate-token)";
    public const string MaintRenewCert = "Rinnova certificato server";
    public const string MaintRestartPawnIo = "Riavvia device PawnIO e servizio";
    public const string MaintGoFingerprint = "Vai all'impronta del certificato";
    public const string MaintUninstall = "Disinstalla host (uninstall.ps1)...";
    public const string MaintDangerTitle = "Zona pericolosa";
    public const string MaintRemoveDataCheck = "Rimuovi anche tutti i dati con -RemoveData (irreversibile: elimina certificato server, chiave privata, configurazione e token; PawnIO non viene disinstallato)";
    public const string MaintActionsTitle = "Azioni di manutenzione";
    public const string MaintTokenCardTitle = "Token corrente";
    public const string MaintLogTitle = "Output sanitizzato (il token non viene mai mostrato in questo riquadro)";
    public const string MaintNoHost = "Host non configurato: eseguire prima l'installazione guidata.";
    public const string MaintVerifyRunning = "Verifica post-installazione in corso...";
    public const string MaintVerifyOk = "Verifica post-installazione completata: OK.";
    public const string MaintVerifyFailed = "Verifica non riuscita: vedere il log e i messaggi azionabili.";
    public const string MaintRotateTitle = "Ruota token";
    public const string MaintRotateHeadline = "Ruotare il token dell'API?";
    public const string MaintRotateMessage = "Il token precedente verrà invalidato immediatamente (senza riavvio del servizio); il nuovo token verrà mostrato solo nel campo mascherato del wizard e dovrà essere incollato subito nell'opzione Token del tile.";
    public const string MaintRotateConfirmLabel = "Ruota token";
    public const string MaintRotateBusy = "Rotazione token in corso...";
    public const string MaintRotateOk = "Nuovo token generato: mostrato solo nel campo mascherato qui sopra. Aggiornare subito l'opzione Token del widget e salvare.";
    public const string MaintRotateFailed = "Rotazione token non riuscita: vedere il log e i messaggi azionabili.";
    public const string MaintRotateUnexpected = "Rotazione token non riuscita per un errore imprevisto.";
    public const string MaintRenewTitle = "Rinnova certificato server";
    public const string MaintRenewHeadline = "Rigenerare il certificato server self-signed?";
    public const string MaintRenewMessage = "Verrà creata una nuova chiave e un nuovo certificato: l'impronta SHA-256 cambierà e dovrà essere aggiornata nell'opzione Certificate fingerprint (SHA-256) del tile HomeCanvas, altrimenti il widget rifiuterà il TLS. Il token esistente non viene modificato né mostrato.";
    public const string MaintRenewConfirmLabel = "Rinnova certificato";
    public const string MaintRenewBusy = "Rinnovo certificato server in corso...";
    public const string MaintRenewOkTitle = "Certificato rinnovato";
    public const string MaintRenewUnexpected = "Rinnovo certificato non riuscito per un errore imprevisto.";
    public const string MaintRestartTitle = "Riavvio PawnIO";
    public const string MaintRestartConfirmTitle = "Riavvio device PawnIO e servizio";
    public const string MaintRestartHeadline = "Riavviare il device PawnIO e il servizio HomeCanvasPcStats?";
    public const string MaintRestartMessage = "Serve se dopo l'installazione dell'ACL la temperatura CPU resta n/d. In alternativa riavviare il PC.";
    public const string MaintRestartConfirmLabel = "Riavvia";
    public const string MaintRestartNoDeviceMessage = "Device PawnIO (ROOT\\PAWNIO\\0000) non rilevato su questo PC: non c'è nulla da riavviare. Se si vuole la temperatura CPU, installare PawnIO dalla pagina dedicata con consenso e verifica, poi eseguire install.ps1/verifica.";
    public const string MaintRestartBusy = "Riavvio device PawnIO e servizio in corso...";
    public const string MaintRestartOk = "Device PawnIO e servizio HomeCanvasPcStats riavviati. Verificare cpu.temp nel widget; in alternativa riavviare il PC.";
    public const string MaintRestartFailed = "Riavvio non completato: riavviare il PC oppure eseguire i comandi pnputil/Restart-Service da PowerShell amministratore.";
    public const string MaintRestartUnexpected = "Riavvio non riuscito per un errore imprevisto.";
    public const string MaintUninstallTitle = "Disinstalla host";
    public const string MaintUninstallHeadline = "Disinstallare l'host HomeCanvasPcStats?";
    public const string MaintUninstallConfirmLabel = "Disinstalla";
    public const string MaintUninstallRemoveDataConfirmTitle = "Conferma rimozione dati";
    public const string MaintUninstallRemoveDataHeadline = "Conferma definitiva di -RemoveData";
    public const string MaintUninstallRemoveDataMessage = "Certificato server, chiave privata, configurazione e hash del token verranno eliminati senza possibilità di recupero. Il token non sarà più recuperabile. Procedere?";
    public const string MaintUninstallRemoveDataConfirmLabel = "Elimina dati e disinstalla";
    public const string MaintUninstallBusy = "Disinstallazione host in corso...";
    public const string MaintUninstallOkRemoveData = "Servizio, regola firewall e dati rimossi; ACL PawnIO ripristinata. PawnIO non è stato disinstallato. Per rimuovere l'eventuale CA pubblica installata in precedenza sul Pi seguire docs/install.md (sezione pulizia CA).";
    public const string MaintUninstallOkKeepData = "Servizio e regola firewall rimossi; ACL PawnIO ripristinata; dati lasciati sul PC. PawnIO non è stato disinstallato. Per rimuovere l'eventuale CA pubblica installata in precedenza sul Pi seguire docs/install.md (sezione pulizia CA).";
    public const string MaintUninstallUnexpected = "Disinstallazione non riuscita per un errore imprevisto.";
    public const string MaintTokenUnavailable = "Nessun token disponibile in questa sessione: non è stato generato né ruotato un nuovo token.";
    public const string MaintTokenCopyAction = "Usare quello configurato in precedenza oppure Manutenzione → Ruota token.";

    public static string MaintInfo(
        string listenAddress,
        int port,
        string panelIp,
        string panelUser,
        bool externalCertificate,
        string? fingerprint,
        string? serviceState,
        bool trayInstalled)
    {
        var serviceText = serviceState switch
        {
            "Running" => "In esecuzione",
            "Stopped" => "Fermo",
            null => "Non installato o non disponibile",
            _ => serviceState,
        };
        return $"Host configurato: https://{listenAddress}:{port} — IP pannello {panelIp}, utente SSH {panelUser}, certificato: {(externalCertificate ? "esterno" : "self-signed")}, impronta SHA-256: {(fingerprint ?? "n/d")}, servizio: {serviceText}, indicatore tray: {(trayInstalled ? "installato (avvio al logon)" : "non trovato")}.";
    }

    public static string MaintRenewSuccessDetail(string fingerprint)
        => $"Nuova impronta SHA-256: {fingerprint}\n\nCopiarla nella pagina 'Impronta del certificato' e incollarla nell'opzione Certificate fingerprint (SHA-256) del tile HomeCanvas, poi salvare. Fino all'aggiornamento il widget rifiuterà il TLS.";

    public static string MaintRenewOkStatus(string fingerprint)
        => $"Certificato server rigenerato: nuova impronta SHA-256 {fingerprint}. Aggiornare l'opzione Certificate fingerprint (SHA-256) nel tile e salvare. Verifica post-installazione OK.";

    public static string MaintUninstallConfirmMessage(bool removeData)
        => "Verranno rimossi il servizio Windows HomeCanvasPcStats e la sola regola firewall 'HomeCanvasPcStats HTTPS'; l'ACL del device PawnIO verrà ripristinata alla security descriptor predefinita (SYSTEM/Administrators). PawnIO NON viene disinstallato.\n" +
           (removeData
               ? "È selezionato -RemoveData: verranno eliminati anche tutti i dati in C:\\ProgramData\\HomeCanvasPcStats (certificato server, chiave privata, configurazione e hash del token): operazione irreversibile."
               : "I dati in C:\\ProgramData\\HomeCanvasPcStats resteranno sul PC (certificato server, chiave privata, configurazione e hash del token).");

    public static string MaintRenewStatusFailed(string prefix, int exitCode, bool timedOut)
        => $"{prefix} non riuscito (codice {exitCode}{(timedOut ? ", timeout" : string.Empty)}): vedere il log e l'esito.";

    public static string MaintStatus(string prefix, int exitCode, bool timedOut)
        => $"{prefix} non riuscita (codice {exitCode}{(timedOut ? ", timeout" : string.Empty)}): vedere il log e i messaggi azionabili.";

    public static string UninstallLog(string message) => "ERRORE: disinstallazione non riuscita: " + message;
    public static string RotateLog(string message) => "ERRORE: rotazione token non riuscita: " + message;
    public static string RenewLog(string message) => "ERRORE: rinnovo certificato non riuscito: " + message;
    public static string RestartLog(string message) => "ERRORE: riavvio non riuscito: " + message;
    public static string ErrorPrefix(string message) => "ERRORE: " + message;

    public static string RotateActionHint => "Azione: il token non è configurato; usare install.ps1 -GenerateToken o reinstallare dal wizard con 'Genera un nuovo token'.";

    public static string RotateTokenStart => "Rotazione token in corso...";

    public static string RotateExecuted => "Esecuzione: HomeCanvasPcStats.exe --rotate-token";
    public static string RenewExecutedPrefix => "Esecuzione: ";
    public static string VerifyExecutedPrefix => "Esecuzione: ";
    public static string InstallExecutedPrefix => "Esecuzione: host\\install.ps1 ";
    public static string UninstallExecuted(bool removeData) => "Esecuzione: host\\uninstall.ps1" + (removeData ? " -RemoveData" : string.Empty);
    public static string RotateTokenSummary(string header) => header + "host\\install.ps1 ";

    public static string UnexpectedWizardError(string message)
        => "Errore imprevisto del wizard: " + message + "\nNessun segreto viene scritto su disco. Riavviare il wizard o usare i comandi manuali di docs/install.md.";

    public static string PawnIoInvalidFileMessage(string problems)
        => "Verifica non riuscita: il file NON verrà eseguito." + Environment.NewLine + "- " + string.Join(Environment.NewLine + "- ", problems);

    public static string PawnIoVerifySuccessPrefix => "Verifica non riuscita: il file NON verrà eseguito.";

    public static string ConfigErrorLine(string error) => "- " + error;
    public static string ConfigWarningLine(string warning) => "- " + warning;

    public static string InstallVerifyInputInvalid(string errors) => "Verifica non eseguita: configurazione non valida." + Environment.NewLine + "- " + string.Join(Environment.NewLine + "- ", errors);
    public static string InstallPreflightFailed(string errors) => "Preflight non superato:\n\n" + errors;

    public static string CopyTokenUnavailableMessage => TokenNoneMessage;
    public static string CopyTokenFailed(string message) => "Copia del token negli appunti non riuscita: " + message;
    public static string CopyFailed(string message) => "Copia negli appunti non riuscita: " + message;

    public static string ServiceRunning => "In esecuzione";
    public static string ServiceStopped => "Fermo";
    public static string ServiceNotInstalled => "Non installato";
    public static string ServiceUnavailable => "Stato non disponibile";

    public static string ClipCopyConfirmation(string confirmation) => confirmation;

    // Etichette, nomi accessibili e messaggi di stato del wizard (#45, pronti per #28).
    public const string PrereqChecklistTitle = "Stato prerequisiti";
    public const string ConfigFormTitle = "Parametri di rete e accesso";
    public const string ConfigTokenTitle = "Token API";
    public const string PawnIoDeviceTitle = "Stato del device PawnIO";
    public const string PrereqOptionalRowTitle = "File opzionale mancante";
    public const string PrereqMetadataUnreadableLog = "[WARN] Servizio/eseguibile presente ma install.json non leggibile: eseguire l'installazione/aggiornamento o -Verify.";
    public const string AccessiblePanelIp = "IP del pannello (Raspberry Pi)";
    public const string AccessibleListenAddress = "IP del PC (ascolto del servizio)";
    public const string AccessiblePanelUser = "Utente SSH del Pi";
    public const string AccessiblePort = "Porta HTTPS";
    public const string AccessiblePawnIoPath = "Percorso installer PawnIO selezionato";
    public const string AccessibleOperationInProgress = "Operazione in corso";
    public const string AccessibleAddress = "Address widget";
    public const string AccessibleTokenMasked = "Token mascherato (disponibile solo in questa sessione)";
    public const string AccessibleFingerprint = "Certificate fingerprint (SHA-256)";
    public const string AccessibleFingerprintInstructions = "Istruzioni per il tile HomeCanvas e pulizia CA legacy";
    public const string AccessibleNextSteps = "Passi per HomeCanvas e riepilogo senza token";
    public const string AccessibleMaintToken = "Token corrente mascherato";
    public const string PawnIoChoiceAccessibleDescription = "Scelta PawnIO: selezionare una delle due opzioni.";
    public const string FooterNetworkRefreshed = "Rete, porta e prerequisiti riletti.";
    public const string FooterPrereqRefreshed = "Prerequisiti riletti.";
    public const string FooterVerifyOk = "Verifica completata: OK.";
    public const string FooterVerifyFailed = "Verifica non riuscita.";
    public const string FooterFinalVerifyOk = "Verifica finale completata: OK.";
    public const string FooterFinalVerifyFailedDetail = "Verifica finale non riuscita: vedere l'esito.";
    public const string FooterFinalVerifyFailed = "Verifica finale non riuscita.";
    public const string BusyFinalVerify = "Verifica finale in corso...";
    public const string InstallUnexpectedError = "Installazione non riuscita per un errore imprevisto: vedere il log sanificato.";
    public const string InstallInProgressSummary = "Installazione in corso...";
    public const string VerifyUnexpectedError = "Verifica non riuscita per un errore imprevisto.";
    public const string FooterInstallCompleted = "Installazione completata.";
    public const string FooterInstallFailed = "Installazione non riuscita.";
    public const string FooterTokenRotated = "Token ruotato: aggiornare il tile.";
    public const string FooterTokenRotateFailed = "Rotazione token non riuscita.";
    public const string FooterCertRenewed = "Certificato rinnovato: aggiornare l'impronta nel tile.";
    public const string FooterCertRenewFailed = "Rinnovo certificato non riuscito.";
    public const string FooterPawnIoRestarted = "Device PawnIO e servizio riavviati.";
    public const string FooterPawnIoRestartFailed = "Riavvio PawnIO/servizio non completato.";
    public const string FooterUninstallCompleted = "Disinstallazione completata.";
    public const string FooterUninstallFailed = "Disinstallazione non riuscita.";
    public const string BusyInstallPawnIo = "Installazione PawnIO in corso (seguire l'eventuale finestra dell'installer)...";
    public const string PawnIoInstallerCompleted = "Installer PawnIO completato.";
    public const string PawnIoInstallNotCompleted = "Installazione PawnIO non completata.";
    public const string PawnIoVerifyReadySuffix = "Pronto per l'installazione: verrà chiesta conferma esplicita prima di eseguire l'installer.";
    public const string PawnIoVerifyFailPrefix = "Verifica non riuscita: il file NON verrà eseguito.";
    public const string PawnIoInstallVerifyFailed = "Verifica non riuscita: nessuna installazione eseguita.";
    public const string PawnIoDownloadOrVerifyFailed = "Download o verifica non riuscita: nessuna installazione eseguita.";
    public const string BusyVerifyPawnIo = "Verifica hash, versione e firma dell'installer PawnIO...";
    public const string FooterPawnIoVerified = "Artefatto PawnIO verificato: hash, versione e firma corrispondono.";
    public const string FooterPawnIoVerifyFailed = "Verifica PawnIO non riuscita: il file non deve essere eseguito.";
    public const string PawnIoDownloadConfirmHeadline = "Scaricare l'installer ufficiale PawnIO 2.2.0?";
    public const string PawnIoDownloadConfirmLabel = "Scarica installer";
    public const string FooterPawnIoDownloadCancelled = "Download PawnIO annullato: nessun download eseguito.";
    public const string PawnIoDownloadInProgress = "Download dell'installer ufficiale PawnIO 2.2.0 in corso dall'URL ufficiale fisso...";
    public const string BusyPawnIoDownload = "Download installer ufficiale PawnIO 2.2.0...";
    public const string PawnIoDownloadFailedStatus = "Download non riuscito: nessun file eseguito.";
    public const string FooterPawnIoDownloadFailed = "Download PawnIO non riuscito.";
    public const string PawnIoDownloadVerifyFailedStatus = "Download completato ma verifica non riuscita: file eliminato.";
    public const string PawnIoDownloadOkStatus = "Download completato: SHA-256, versione e firma verificati; pronto per la conferma di installazione.";
    public const string FooterPawnIoDownloaded = "Installer PawnIO 2.2.0 scaricato e verificato.";
    public const string MaintRenewOkMessage = "Certificato server rigenerato con successo.";
    public const string MaintRenewOkHeadline = "Certificato server rigenerato";
    public const string PawnIoInstallNotStarted = "installa PawnIO (arrestato: installer non ancora eseguito)";
    public const string PawnIoInstallDoneByWizard = "installa PawnIO (installato dal wizard dopo verifica e conferma)";
    public const string PawnIoSkippedDevicePresent = "continua senza installare PawnIO (device già presente: ACL applicata da install.ps1)";
    public const string PawnIoSkipped = "continua senza PawnIO (cpu.temp n/d / cpu_temp_unavailable)";

    public static string PawnIoDownloadProgress(long bytesReceived, long? totalBytes)
    {
        var total = totalBytes is > 0 ? $" / {totalBytes.Value / 1024} KB" : string.Empty;
        return $"Download in corso: {bytesReceived / 1024} KB{total}";
    }

    public static string MaintExecutableMissing(string path)
        => "Eseguibile installato non trovato: " + path + ". Eseguire prima l'installazione dell'host.";

    public static string MaintRenewStatusMessage(string fingerprint)
        => "Certificato server rigenerato: nuova impronta SHA-256 " + fingerprint + ". Aggiornare l'opzione Certificate fingerprint (SHA-256) nel tile e salvare. Verifica post-installazione OK.";

    // Revisione UX #45 (22/12/2026): badge colorati, rete in evidenza, device PawnIO, riepilogo strutturato, nuova pagina Passi.
    public const string ConfigNetworkHelp = "Il PC deve stare sulla stessa rete privata del pannello. Controlla gli indirizzi rilevati e premi 'Ricontrolla rete e porta' per verificare profilo Private, IP e porta.";
    public const string ConfigNetworkCheckOkTitle = "Rete e porta verificate";
    public const string ConfigNetworkCheckOkDetail = "Profilo Private, IP privato attivo e porta libera: puoi procedere.";
    public const string ConfigNetworkCheckWarnTitle = "Configurazione valida con avvisi";
    public const string ConfigNetworkCheckErrorTitle = "Configurazione da correggere";
    public const string FooterNetworkCheckOk = "Rete e porta verificate: OK.";
    public const string FooterNetworkCheckFailed = "Controllo rete e porta non superato: vedere i messaggi.";
    public const string PawnIoDeviceNoticeTitle = "Device PawnIO già rilevato su questo PC";
    public const string PawnIoDeviceNoticeBody = "Non viene installato nulla scegliendo 'Continua senza PawnIO': install.ps1 applicherà/verificherà comunque l'ACL ristretta al solo account del servizio. Se dopo l'installazione cpu.temp resta n/d, in Manutenzione puoi riavviare device e servizio oppure riavviare il PC.";
    public const string InstallSummaryOperationTitle = "Operazione";
    public const string InstallSummaryTokenTitle = "Token";
    public const string InstallSummaryPawnIoTitle = "PawnIO";
    public const string InstallSummaryChecksTitle = "Verifica automatica";
    public const string InstallSummaryInvalidTitle = "Configurazione non valida";
    public const string NextStepsNextButton = "Passi HomeCanvas";

    public static string InstallSummaryOperationValue(string panelIp, string listenAddress, int port, string panelUser, bool generateToken)
        => $"host\\install.ps1 -PanelIp {panelIp} -ListenAddress {listenAddress} -Port {port} -PanelUser {panelUser}{(generateToken ? " -GenerateToken" : string.Empty)}";

    public static string InstallSummaryTokenValue(bool newToken)
        => newToken ? "nuovo token generato e mostrato una sola volta nel campo mascherato." : "token esistente conservato, nessun nuovo token mostrato.";

    public static string InstallSummaryPawnIoValue(string description) => description + ".";
}
