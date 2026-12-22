using System.Text.RegularExpressions;

namespace PFMonitor.Setup.Core;

/// <summary>Dati dell'installer PawnIO letti dal file scelto dall'utente (nessun download).</summary>
public sealed record PawnIoArtifactInfo(
    string FilePath,
    string? Sha256,
    string? FileVersion,
    string? ProductVersion,
    string? SignatureStatus,
    string? SignerSubject,
    string? SignerName = null);

public sealed record PawnIoValidationResult(bool IsValid, IReadOnlyList<string> Problems, string Summary)
{
    public string ProblemText => string.Join(Environment.NewLine, Problems);
}

/// <summary>
/// Regole della scelta PawnIO: versione 2.2.0 verificata in Fase 0, hash SHA-256 e firma Authenticode namazso.eu.
/// Il wizard può scaricare l'installer ufficiale solo dopo consenso esplicito (#43), verifica sempre
/// hash/versione/firma prima dell'esecuzione e non include l'artefatto; non modifica HVCI o blocklist dei driver.
/// </summary>
public static class PawnIoPolicy
{
    public const string ExpectedVersionDisplay = "2.2.0";
    public const string ExpectedFileVersion = "2.2.0.0";
    public const string ExpectedSha256 = "1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032";
    public const string ExpectedSigner = "namazso.eu";
    public const string OfficialRepositoryUrl = "https://github.com/namazso/PawnIO";
    public const string OfficialDownloadUrl = PawnIoDownloadPolicy.OfficialDownloadUrl;
    public const string OfficialWikiUrl = "https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/wiki/PawnIO";
    public const string EvidenceReportPath = "docs/fase-0-report.md";
    public const string AclEvidenceReportPath = "docs/fase-3-pawnio-acl-report.md";

    public static PawnIoValidationResult Validate(PawnIoArtifactInfo? info)
    {
        var problems = new List<string>();
        if (info is null)
        {
            problems.Add("Nessun installer PawnIO selezionato. Scegliere il file ufficiale PawnIO_setup.exe 2.2.0 e verificarlo, oppure selezionare \"Continua senza PawnIO\".");
            return new PawnIoValidationResult(false, problems, "PawnIO non verificato.");
        }

        if (string.IsNullOrWhiteSpace(info.FilePath) || !File.Exists(info.FilePath))
            problems.Add("File installer PawnIO non trovato. Selezionare il file ufficiale PawnIO_setup.exe scaricato dalla fonte ufficiale oppure usare il download guidato con consenso.");

        var sha = (info.Sha256 ?? string.Empty).Trim();
        if (!string.Equals(sha, ExpectedSha256, StringComparison.OrdinalIgnoreCase))
        {
            problems.Add($"Hash SHA-256 non corrispondente: atteso {ExpectedSha256} per PawnIO {ExpectedVersionDisplay}, trovato {(sha.Length == 0 ? "n/d" : sha)}. Scaricare l'installer dalla fonte ufficiale e non eseguirlo se l'hash non coincide.");
        }

        if (!IsExpectedFileVersion(info.FileVersion))
        {
            var found = string.IsNullOrWhiteSpace(info.FileVersion) ? "n/d" : info.FileVersion!.Trim();
            problems.Add($"Versione file non corrispondente: attesa {ExpectedFileVersion} (PawnIO {ExpectedVersionDisplay}), trovata {found}. Per una versione diversa serve nuova verifica/approvazione.");
        }

        var status = (info.SignatureStatus ?? string.Empty).Trim();
        if (!string.Equals(status, "Valid", StringComparison.OrdinalIgnoreCase))
        {
            problems.Add($"Firma Authenticode non valida o assente (stato: {(status.Length == 0 ? "n/d" : status)}). Non eseguire il file.");
        }
        else if (!SignerMatches(info.SignerSubject, info.SignerName))
        {
            var signer = string.IsNullOrWhiteSpace(info.SignerSubject) ? "n/d" : info.SignerSubject!.Trim();
            problems.Add($"Firmatario Authenticode inatteso: atteso {ExpectedSigner}, trovato {signer}. Non eseguire il file.");
        }

        if (problems.Count > 0)
            return new PawnIoValidationResult(false, problems, "Verifica PawnIO non riuscita: il file non verrà eseguito.");

        return new PawnIoValidationResult(
            true,
            Array.Empty<string>(),
            $"PawnIO {ExpectedVersionDisplay} verificato: SHA-256 {ExpectedSha256} coincide, versione file {ExpectedFileVersion}, firma Authenticode valida ({ExpectedSigner}).");
    }

    public static bool IsExpectedFileVersion(string? version)
    {
        if (string.IsNullOrWhiteSpace(version))
            return false;
        var trimmed = version.Trim();
        if (string.Equals(trimmed, ExpectedFileVersion, StringComparison.Ordinal))
            return true;
        // Alcuni installer espongono 2.2.0 senza il quarto campo: accettiamo solo 2.2.0.0 o 2.2.0.
        return string.Equals(trimmed, ExpectedVersionDisplay, StringComparison.Ordinal);
    }

    public static bool SignerMatches(string? subject, string? signerName = null)
    {
        if (!string.IsNullOrWhiteSpace(subject))
        {
            var normalized = subject.Trim();
            return Regex.IsMatch(normalized, @"(?:^|,\s*)CN=namazso\.eu(?:,|$)", RegexOptions.IgnoreCase) &&
                   Regex.IsMatch(normalized, @"(?:^|,\s*)O=namazso(?:,|$)", RegexOptions.IgnoreCase);
        }
        return !string.IsNullOrWhiteSpace(signerName) &&
               string.Equals(signerName.Trim(), ExpectedSigner, StringComparison.OrdinalIgnoreCase);
    }

    public static string BuildExplanationText()
        => "PawnIO è un driver di terze parti open source e firmato digitalmente, usato da LibreHardwareMonitor per leggere i sensori della CPU. Non è un programma malevolo, ma è un driver di terze parti: richiede consenso esplicito, privilegi di amministratore e verifica dell'artefatto. Il wizard può scaricare l'installer ufficiale 2.2.0 solo dopo un'azione e un consenso esplicito dell'utente (nessun download automatico o silenzioso), verifica sempre SHA-256, versione file e firma Authenticode prima di eseguirlo e non include l'artefatto nel pacchetto; non disabilita HVCI né la blocklist dei driver.";

    public static string BuildVerifiedDataText()
        => $"Dati verificati in Fase 0: PawnIO {ExpectedVersionDisplay}, SHA-256 {ExpectedSha256}, firma Authenticode {ExpectedSigner}, versione file {ExpectedFileVersion} (evidenze: {EvidenceReportPath}, {AclEvidenceReportPath}). Per una versione diversa serve nuova verifica/approvazione. Fonte ufficiale del download guidato: {OfficialDownloadUrl} (URL fisso 2.2.0; nessun URL latest).";

    public static string BuildWithoutPawnIoText()
        => "Senza PawnIO il widget funziona regolarmente per CPU %, GPU % e temperatura GPU; la temperatura CPU resterà n/d con codice cpu_temp_unavailable finché PawnIO non viene installato. Non è un errore bloccante: è possibile cambiare scelta in seguito dal wizard (Manutenzione) oppure installando PawnIO separatamente con consenso e rieseguendo l'installazione/verifica.";
}
