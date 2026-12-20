namespace PFMonitor.Setup.Core;

/// <summary>Segnalazione di rete rilevata sul PC.</summary>
public sealed record NetworkAddressInfo(
    string IpAddress,
    int InterfaceIndex,
    string InterfaceAlias,
    string NetworkCategory,
    bool AdapterUp);

/// <summary>Fotografia degli indirizzi IPv4 privati e del relativo profilo di rete.</summary>
public sealed record NetworkSnapshot(IReadOnlyList<NetworkAddressInfo> Addresses);

public sealed record PreflightResult(
    bool CanProceed,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> ListenCandidates,
    string? SuggestedListenAddress)
{
    public string ErrorText => string.Join(Environment.NewLine, Errors);
    public string WarningText => string.Join(Environment.NewLine, Warnings);
}

public static class NetworkPreflight
{
    public static PreflightResult Evaluate(NetworkSnapshot? snapshot, WizardInput? input, bool portOccupiedByOtherProcess)
    {
        var errors = new List<string>();
        var warnings = new List<string>();
        var addresses = snapshot?.Addresses ?? Array.Empty<NetworkAddressInfo>();

        var candidates = addresses
            .Where(a => a.AdapterUp && SetupInputRules.IsPrivateIPv4(a.IpAddress))
            .Select(a => a.IpAddress.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (input is null)
        {
            errors.Add("Configurazione mancante: indicare IP del Pi, IP del PC, porta e utente SSH.");
            return new PreflightResult(false, errors, warnings, candidates, candidates.Count == 1 ? candidates[0] : null);
        }

        var normalized = input.Normalized();
        var suggested = candidates.Count == 1 ? candidates[0] : null;

        if (candidates.Count == 0)
        {
            errors.Add("Nessun indirizzo IPv4 privato attivo rilevato (10/8, 172.16/12 o 192.168/16). Collegare il PC alla rete locale privata e riprovare.");
        }
        else if (candidates.Count > 1)
        {
            warnings.Add("Sono stati rilevati più indirizzi IPv4 privati attivi (" + string.Join(", ", candidates) + "): selezionare l'IP del PC che si trova sulla stessa rete privata del pannello.");
        }

        if (!string.IsNullOrEmpty(normalized.ListenAddress) && SetupInputRules.IsPrivateIPv4(normalized.ListenAddress))
        {
            var matching = addresses
                .Where(a => string.Equals(a.IpAddress.Trim(), normalized.ListenAddress, StringComparison.Ordinal))
                .ToList();
            if (candidates.Count > 0 && !candidates.Contains(normalized.ListenAddress, StringComparer.Ordinal))
            {
                errors.Add($"L'IP del PC {normalized.ListenAddress} non è tra gli indirizzi IPv4 privati attivi rilevati ({string.Join(", ", candidates)}). Selezionare l'indirizzo corretto o collegare la rete.");
            }
            else if (matching.Count > 0 && !matching.Any(a => a.AdapterUp))
            {
                errors.Add($"L'interfaccia di rete con IP {normalized.ListenAddress} non è attiva. Collegare la rete o scegliere un altro indirizzo.");
            }
            else if (matching.Count > 0 && !matching.Any(a => string.Equals(a.NetworkCategory, "Private", StringComparison.OrdinalIgnoreCase)))
            {
                var info = matching.FirstOrDefault(a => a.AdapterUp) ?? matching[0];
                var command = $@"Set-NetConnectionProfile -InterfaceIndex {info.InterfaceIndex} -NetworkCategory Private";
                errors.Add($"La rete di {normalized.ListenAddress} ({info.InterfaceAlias}, interfaccia {info.InterfaceIndex}) non è impostata come Privata: la regola firewall usa solo il profilo Private. Impostarla da Impostazioni di Windows → Rete e Internet → Proprietà → Profilo di rete: Privata, oppure da PowerShell amministratore: {command}");
            }
        }

        if (portOccupiedByOtherProcess && SetupInputRules.IsValidPort(normalized.Port))
        {
            errors.Add($"La porta TCP {normalized.Port} è già occupata da un altro programma su {normalized.ListenAddress}. Chiudere il programma che la usa o scegliere un'altra porta (es. 8766) e usare la stessa porta nell'opzione Address del widget.");
        }

        var inputValidation = WizardInputValidator.Validate(normalized);
        errors.InsertRange(0, inputValidation.Errors);

        return new PreflightResult(errors.Count == 0, errors, warnings, candidates, suggested);
    }
}
