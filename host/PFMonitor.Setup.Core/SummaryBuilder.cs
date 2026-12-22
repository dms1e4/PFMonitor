namespace PFMonitor.Setup.Core;

public sealed record SummaryModel(
    string ListenAddress,
    int Port,
    string PanelIp,
    string PanelUser,
    string? CertificateFingerprint,
    bool ExternalCertificate,
    bool TokenAvailable,
    bool PawnIoDevicePresent,
    bool PawnIoInstallChosen,
    string? HostVersion = null)
{
    public string WidgetAddress => HomeCanvasInstructions.BuildWidgetAddress(ListenAddress, Port);
    public string PanelEditorUrl => HomeCanvasInstructions.BuildPanelEditorUrl(PanelIp);
}

/// <summary>
/// Testi di configurazione HomeCanvas e riepilogo finale. Non accetta il token: nessun segreto
/// può finire nel riepilogo o negli appunti tramite questo testo.
/// </summary>
public static class HomeCanvasInstructions
{
    public static string BuildWidgetAddress(string listenAddress, int port)
        => $"https://{listenAddress.Trim()}:{port}";

    public static string BuildWidgetStatsUrl(string listenAddress, int port)
        => $"https://{listenAddress.Trim()}:{port}/v1/stats";

    public static string BuildHealthUrl(string listenAddress, int port)
        => $"https://{listenAddress.Trim()}:{port}/v1/health";

    public static string BuildPanelEditorUrl(string panelIp)
        => $"http://{panelIp.Trim()}:8090";

    public static string BuildFingerprintText(
        string? fingerprint,
        string? serverExpiresUtc,
        string listenAddress,
        int port,
        bool externalCertificate)
    {
        var normalized = CertificateFingerprint.Normalize(fingerprint);
        if (normalized is null)
        {
            return "Impronta del certificato non ancora disponibile: eseguire l'installazione o la verifica (-Verify) per calcolare l'impronta SHA-256 del certificato server.";
        }

        var lines = new List<string>
        {
            $"Certificate fingerprint (SHA-256): {normalized}",
            $"Copiare l'impronta nell'opzione Certificate fingerprint (SHA-256) del tile HomeCanvas (Address {BuildWidgetAddress(listenAddress.Trim(), port)}).",
            "Il widget accetta solo il certificato del PC con questa impronta SHA-256 durante l'handshake TLS: non serve installare alcuna CA sul Raspberry Pi.",
        };
        if (externalCertificate)
            lines.Add("Certificato server esterno: sostituzione manuale; ogni sostituzione cambia l'impronta e richiede di aggiornare il tile.");
        else
            lines.Add("Certificato server self-signed: conservato fino a -RenewCertificate o cambio IP del PC; ogni rigenerazione cambia l'impronta e richiede di aggiornare il tile.");
        if (!string.IsNullOrWhiteSpace(serverExpiresUtc))
            lines.Add("Scadenza certificato server: " + serverExpiresUtc.Trim());
        return string.Join(Environment.NewLine, lines);
    }

    public static string BuildLegacyCaCleanupText(string? panelIp, string? panelUser)
    {
        var ip = panelIp?.Trim() ?? string.Empty;
        var user = panelUser?.Trim() ?? string.Empty;
        if (!SetupInputRules.IsPrivateIPv4(ip))
            ip = "<IP_PI>";
        if (!SetupInputRules.IsValidPanelUser(user))
            user = "<UTENTE_PI>";
        return string.Join(Environment.NewLine, new[]
        {
            "Se in passato era stata installata la CA pubblica sul Raspberry Pi (non più necessaria per il widget), rimuoverla con:",
            $"ssh {user}@{ip} \"sudo rm -f /usr/local/share/ca-certificates/pfmonitor-host-ca.crt && sudo update-ca-certificates --fresh && rm -f /tmp/pfmonitor-ca.crt /tmp/install-panel-ca.sh\"",
            "Poi riavviare HomeCanvas (Settings → System → Restart oppure systemctl --user restart homecanvas.service).",
        });
    }

    public static string BuildNextStepsText(SummaryModel model)
    {
        var normalizedFingerprint = CertificateFingerprint.Normalize(model.CertificateFingerprint);
        var lines = new List<string>
        {
            "Prossimi passi in HomeCanvas (dal browser di un PC o telefono sulla stessa rete privata):",
            "1. Sul pannello fisico toccare Settings (ingranaggio) → Display → Dashboard e attivare \"Widgets written in Dart\". L'editor non può attivarlo.",
            $"2. Aprire {model.PanelEditorUrl} nel browser e accedere con il codice temporaneo mostrato sul pannello.",
            "3. Installare il widget: nella prova locale Fase 5 usare Custom widgets → Upload a widget e selezionare exports/dms1e4_pc_stats_custom.dart; dopo #29, con repository pubblico, usare Add-ons → Third-party libraries → dms1e4/PFMonitor.",
            "4. Nel Dashboard aggiungere una pagina di prova, scegliere Home lab → PC stats e selezionare il tile.",
            "5. Nel pannello Widget impostare Address = {0}; in Certificate fingerprint (SHA-256) incollare l'impronta del certificato del PC mostrata qui sotto; in Token incollare il token mostrato nel campo mascherato del wizard se l'host lo richiede; fare clic su Save to panel.".Replace("{0}", model.WidgetAddress),
        };
        if (normalizedFingerprint is not null)
            lines.Add($"Certificate fingerprint (SHA-256): {normalizedFingerprint}");
        else
            lines.Add("Certificate fingerprint (SHA-256): non disponibile in questa sessione; eseguire install.ps1 o -Verify e copiarla nel tile.");
        lines.Add("Il widget accetta solo il certificato del PC con questa impronta SHA-256 durante l'handshake TLS: nessuna CA va installata sul Raspberry Pi.");
        if (model.ExternalCertificate)
            lines.Add("Certificato server esterno: rinnovo e sostituzione sono gestiti manualmente; ogni sostituzione cambia l'impronta e richiede di aggiornare il tile.");
        else
            lines.Add("Certificato server self-signed: conservato fino a -RenewCertificate o cambio IP del PC; ogni rigenerazione cambia l'impronta e richiede di aggiornare il tile.");
        lines.Add("Token: il valore non è incluso in questo riepilogo; copiarlo dal campo mascherato del wizard. Se perso o non disponibile usare Manutenzione → Ruota token (--rotate-token) e aggiornare subito l'opzione Token del tile.");
        lines.Add("6. Verificare sul pannello CPU %, GPU % e temperatura GPU. La temperatura CPU è numerica se PawnIO è installato e l'ACL del device è attiva; senza PawnIO resta n/d con nota cpu_temp_unavailable, senza falso allarme.");
        lines.Add("Indicatore tray: PFMonitor.Tray.exe viene installato in C:\\Program Files\\PFMonitor e parte al successivo accesso (avvio automatico per tutti gli utenti). Mostra lo stato del servizio, apre i dettagli, Servizi Windows e questo wizard in Manutenzione; senza icona lo stato si verifica da Servizi Windows, Get-Service HomeCanvasPcStats o Manutenzione → Verifica (-Verify).");
        lines.Add(BuildLegacyCaCleanupText(model.PanelIp, model.PanelUser));

        if (!model.TokenAvailable)
            lines.Add("Token: in questa sessione non è stato generato un nuovo token; usare quello configurato in precedenza oppure Manutenzione → Ruota token e aggiornare l'opzione Token del tile.");

        if (model.PawnIoDevicePresent)
            lines.Add("PawnIO: device ROOT\\PAWNIO\\0000 rilevato; l'installer applica/verifica l'ACL ristretta al solo service account. Se dopo l'installazione cpu.temp resta n/d, usare Manutenzione → Riavvia device PawnIO e servizio oppure riavviare il PC.");
        else if (model.PawnIoInstallChosen)
            lines.Add("PawnIO: installazione richiesta ma device non rilevato; ripetere la verifica o l'installazione dalla pagina PawnIO, poi rieseguire l'installazione/verifica dell'host.");
        else
            lines.Add("PawnIO: scelta di continuare senza PawnIO; cpu.temp resterà n/d con cpu_temp_unavailable finché non lo si installa (con consenso e verifica) dalla pagina PawnIO o in seguito e si riesegue install.ps1.");

        lines.Add("Sicurezza: solo HTTPS con verifica TLS e pinning dell'impronta SHA-256 del certificato server, firewall ristretto all'IP esatto del Pi e profilo Private, nessun port forwarding, servizio non amministratore NT SERVICE\\HomeCanvasPcStats, nessuna modifica a HVCI o blocklist driver.");
        return string.Join(Environment.NewLine, lines);
    }
}
