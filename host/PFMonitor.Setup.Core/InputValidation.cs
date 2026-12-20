namespace PFMonitor.Setup.Core;

/// <summary>Regole di validazione condivise dal wizard e dai test (stesse regole di install.ps1).</summary>
public static class SetupInputRules
{
    public static bool IsPrivateIPv4(string? address)
    {
        if (string.IsNullOrWhiteSpace(address))
            return false;
        var trimmed = address.Trim();
        var parts = trimmed.Split('.');
        if (parts.Length != 4)
            return false;
        var bytes = new byte[4];
        for (var i = 0; i < 4; i++)
        {
            var part = parts[i];
            if (part.Length == 0 || part.Length > 3)
                return false;
            if (part.Length > 1 && part[0] == '0')
                return false;
            if (!byte.TryParse(part, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out bytes[i]))
                return false;
        }
        if (bytes[0] == 10)
            return true;
        if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
            return true;
        if (bytes[0] == 192 && bytes[1] == 168)
            return true;
        return false;
    }

    public static bool IsValidPanelUser(string? user)
    {
        if (string.IsNullOrEmpty(user))
            return false;
        foreach (var c in user)
        {
            var ok = (c >= 'A' && c <= 'Z') ||
                     (c >= 'a' && c <= 'z') ||
                     (c >= '0' && c <= '9') ||
                     c == '.' || c == '_' || c == '-';
            if (!ok)
                return false;
        }
        return true;
    }

    public static bool IsValidPort(int port) => port >= 1 && port <= 65535;
}

/// <summary>Dati inseriti dall'utente nel wizard.</summary>
public sealed record WizardInput
{
    public const int DefaultPort = 8765;
    public const string DefaultPanelUser = "pi";

    public string PanelIp { get; init; } = string.Empty;
    public string ListenAddress { get; init; } = string.Empty;
    public int Port { get; init; } = DefaultPort;
    public string PanelUser { get; init; } = DefaultPanelUser;
    public bool GenerateToken { get; init; }

    public WizardInput Normalized() => this with
    {
        PanelIp = PanelIp.Trim(),
        ListenAddress = ListenAddress.Trim(),
        PanelUser = PanelUser.Trim(),
    };
}

public sealed record ValidationResult(bool IsValid, IReadOnlyList<string> Errors)
{
    public string ErrorText => string.Join(Environment.NewLine, Errors);
}

public static class WizardInputValidator
{
    public static ValidationResult Validate(WizardInput? input)
    {
        var errors = new List<string>();
        if (input is null)
        {
            errors.Add("Configurazione mancante: compilare indirizzo del Pi, indirizzo del PC, porta e utente SSH.");
            return new ValidationResult(false, errors);
        }

        var normalized = input.Normalized();

        if (string.IsNullOrEmpty(normalized.PanelIp))
            errors.Add("Indicare l'IP IPv4 privato del pannello (Raspberry Pi), ad esempio 192.168.1.221.");
        else if (!SetupInputRules.IsPrivateIPv4(normalized.PanelIp))
            errors.Add("L'IP del pannello deve essere un indirizzo IPv4 privato (10/8, 172.16/12 o 192.168/16), senza porta né percorso.");
        if (string.IsNullOrEmpty(normalized.ListenAddress))
            errors.Add("Indicare l'IP IPv4 privato del PC su cui ascolta il servizio.");
        else if (!SetupInputRules.IsPrivateIPv4(normalized.ListenAddress))
            errors.Add("L'IP del PC deve essere un indirizzo IPv4 privato (10/8, 172.16/12 o 192.168/16).");
        if (SetupInputRules.IsPrivateIPv4(normalized.PanelIp) && SetupInputRules.IsPrivateIPv4(normalized.ListenAddress) &&
            string.Equals(normalized.PanelIp, normalized.ListenAddress, StringComparison.Ordinal))
            errors.Add("L'IP del PC e l'IP del pannello devono essere indirizzi diversi.");
        if (!SetupInputRules.IsValidPort(normalized.Port))
            errors.Add("La porta TCP deve essere compresa tra 1 e 65535 (predefinita 8765).");
        if (string.IsNullOrEmpty(normalized.PanelUser))
            errors.Add("Indicare l'utente SSH del Raspberry Pi (predefinito pi).");
        else if (!SetupInputRules.IsValidPanelUser(normalized.PanelUser))
            errors.Add("L'utente SSH del Pi può contenere solo lettere, cifre, punto, trattino o underscore.");

        return new ValidationResult(errors.Count == 0, errors);
    }
}
