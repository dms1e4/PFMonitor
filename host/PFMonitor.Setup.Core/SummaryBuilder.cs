namespace PFMonitor.Setup.Core;

public sealed record SummaryModel(
    string ListenAddress,
    int Port,
    string PanelIp,
    string PanelUser,
    string? CaCertificatePath,
    bool ManagedCa,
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

    public static string BuildNextStepsText(SummaryModel model)
    {
        var lines = new List<string>
        {
            "Prossimi passi in HomeCanvas (dal browser di un PC o telefono sulla stessa rete privata):",
            "1. Sul pannello fisico toccare Settings (ingranaggio) → Display → Dashboard e attivare \"Widgets written in Dart\". L'editor non può attivarlo.",
            $"2. Aprire {model.PanelEditorUrl} nel browser e accedere con il codice temporaneo mostrato sul pannello.",
            "3. Installare il widget: nella prova locale Fase 5 usare Custom widgets → Upload a widget e selezionare exports/dms1e4_pc_stats_custom.dart; dopo #29, con repository pubblico, usare Add-ons → Third-party libraries → dms1e4/PFMonitor.",
            "4. Nel Dashboard aggiungere una pagina di prova, scegliere Home lab → PC stats e selezionare il tile.",
            "5. Nel pannello Widget impostare Address = {0}; in Token incollare il token mostrato nel campo mascherato del wizard se l'host lo richiede; fare clic su Save to panel.".Replace("{0}", model.WidgetAddress),
            "Token: il valore non è incluso in questo riepilogo; copiarlo dal campo mascherato del wizard. Se perso o non disponibile usare Manutenzione → Ruota token (--rotate-token) e aggiornare subito l'opzione Token del tile.",
            "6. Verificare sul pannello CPU %, GPU % e temperatura GPU. La temperatura CPU è numerica se PawnIO è installato e l'ACL del device è attiva; senza PawnIO resta n/d con nota cpu_temp_unavailable, senza falso allarme.",
        };

        if (model.ManagedCa)
        {
            if (!string.IsNullOrWhiteSpace(model.CaCertificatePath))
                lines.Add($"CA locale: il certificato pubblico da installare sul Pi è {model.CaCertificatePath} (trasferire solo ca.crt, mai ca.key/server.key/server.crt).");
            lines.Add("Se il pannello mostra un errore TLS/CA, ripetere l'installazione della CA pubblica sul Pi dalla pagina dedicata del wizard o con i comandi scp/ssh copiabili.");
        }
        else
        {
            lines.Add("Certificato server esterno: installare sul Pi la CA che ha firmato il certificato; il wizard non genera/esporta una CA locale.");
        }

        if (!model.TokenAvailable)
            lines.Add("Token: in questa sessione non è stato generato un nuovo token; usare quello configurato in precedenza oppure Manutenzione → Ruota token e aggiornare l'opzione Token del tile.");

        if (model.PawnIoDevicePresent)
            lines.Add("PawnIO: device ROOT\\PAWNIO\\0000 rilevato; l'installer applica/verifica l'ACL ristretta al solo service account. Se dopo l'installazione cpu.temp resta n/d, usare Manutenzione → Riavvia device PawnIO e servizio oppure riavviare il PC.");
        else if (model.PawnIoInstallChosen)
            lines.Add("PawnIO: installazione richiesta ma device non rilevato; ripetere la verifica o l'installazione dalla pagina PawnIO, poi rieseguire l'installazione/verifica dell'host.");
        else
            lines.Add("PawnIO: scelta di continuare senza PawnIO; cpu.temp resterà n/d con cpu_temp_unavailable finché non lo si installa (con consenso e verifica) dalla pagina PawnIO o in seguito e si riesegue install.ps1.");

        lines.Add("Sicurezza: solo HTTPS con verifica TLS, firewall ristretto all'IP esatto del Pi e profilo Private, nessun port forwarding, servizio non amministratore NT SERVICE\\HomeCanvasPcStats, nessuna modifica a HVCI o blocklist driver.");
        return string.Join(Environment.NewLine, lines);
    }

    public static string BuildPanelCaNote(bool managedCa, string? caPath)
    {
        if (!managedCa)
            return "Certificato server esterno: sul Pi va installata la CA che ha firmato il certificato. I comandi automatici per la CA locale non sono disponibili; seguire la guida del proprio certificato.";
        var path = string.IsNullOrWhiteSpace(caPath) ? "C:\\ProgramData\\HomeCanvasPcStats\\ca.crt" : caPath;
        return $"Trasferire sul Pi SOLO il certificato pubblico {path} e lo script tools/install-panel-ca.sh. Il wizard esegue scp/ssh in una finestra interattiva: le password SSH e sudo vengono digitate lì e non vengono salvate. Usare ssh -t se sudo richiede un terminale.";
    }
}
