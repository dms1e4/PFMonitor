using System.Text.RegularExpressions;

namespace PFMonitor.Setup.Core;

public enum OutputLevel
{
    Info,
    Ok,
    Warn,
    Fail,
    Error,
}

public sealed record OutputEntry(OutputLevel Level, string Message);

public sealed record ParsedOperationOutput
{
    public IReadOnlyList<OutputEntry> Entries { get; init; } = Array.Empty<OutputEntry>();
    public IReadOnlyList<string> Lines { get; init; } = Array.Empty<string>();
    public string? Token { get; init; }
    public bool Completed { get; init; }
    public bool VerificationCompleted { get; init; }
    public IReadOnlyList<string> Failures { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();
    public bool HasProblems => Failures.Count > 0 || Errors.Count > 0;
    public string ErrorText
    {
        get
        {
            var all = new List<string>();
            all.AddRange(Errors);
            all.AddRange(Failures);
            return string.Join(Environment.NewLine, all.Distinct(StringComparer.Ordinal));
        }
    }
}

/// <summary>
/// Interpreta l'output di install.ps1, -Verify, uninstall.ps1, --rotate-token e dello script CA sul Pi.
/// Il token viene estratto una sola volta in memoria e rimosso da qualunque riga mostrata o registrata.
/// </summary>
public static class OutputParser
{
    public const string TokenPlaceholder = "[TOKEN_MASCHERATO: mostrato una sola volta nel campo Token, non salvato]";
    public const string RotatedTokenLine = "Nuovo token generato: mostrato una sola volta nel campo Token (mascherato). Aggiornare subito l'opzione Token del tile e salvare.";

    private const string TokenPattern = "[A-Za-z0-9_-]{8,}";
    private static readonly Regex TokenLineRegex = new(@"^\s*Token:\s*(?<token>[A-Za-z0-9_-]{8,})\s*$", RegexOptions.Compiled);
    private static readonly Regex TokenLineLooseRegex = new(@"^(\s*Token:\s*)\S+.*$", RegexOptions.Compiled);
    private static readonly Regex StatusLineRegex = new(@"^\[(?<level>OK|WARN|FAIL)\]\s*(?<message>.*)$", RegexOptions.Compiled);
    private static readonly Regex BareTokenRegex = new(@"^[A-Za-z0-9_-]{40,64}$", RegexOptions.Compiled);
    private static readonly Regex ErrorPrefixRegex = new(@"ERRORE:\s*(?<message>.*)$", RegexOptions.Compiled);
    private static readonly Regex NoiseLineRegex = new(
        @"^(?:\+|At line:|At char:|CategoryInfo\b|FullyQualifiedErrorId\b|~~|ParentContainsErrorRecordException\b|System\.Management\.Automation\.)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static IReadOnlyList<string> SplitLines(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return Array.Empty<string>();
        return text.Replace("\r\n", "\n").Replace('\r', '\n')
            .Split('\n', StringSplitOptions.None)
            .Select(l => l.TrimEnd())
            .Where(l => l.Length > 0)
            .ToList();
    }

    public static string Sanitize(string? text, string? token)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;
        var result = text;
        if (!string.IsNullOrEmpty(token))
            result = result.Replace(token, TokenPlaceholder, StringComparison.Ordinal);
        result = Regex.Replace(result, @"(\bToken:\s*)" + TokenPattern, m => m.Groups[1].Value + TokenPlaceholder, RegexOptions.IgnoreCase);
        return result;
    }

    public static string SanitizeLine(string line, string? token)
    {
        if (string.IsNullOrEmpty(line))
            return string.Empty;
        if (!string.IsNullOrEmpty(token) && line.Contains(token, StringComparison.Ordinal))
            return Sanitize(line, token);
        return Sanitize(line, null);
    }

    public static ParsedOperationOutput ParseScriptOutput(string? stdout, string? stderr, bool expectToken = true)
    {
        _ = expectToken;
        var entries = new List<OutputEntry>();
        var lines = new List<string>();
        var failures = new List<string>();
        var errors = new List<string>();
        string? token = null;
        var completed = false;
        var verificationCompleted = false;

        foreach (var rawLine in SplitLines(stdout))
        {
            var trimmed = rawLine.Trim();
            var tokenMatch = TokenLineRegex.Match(trimmed);
            if (tokenMatch.Success)
            {
                var candidate = tokenMatch.Groups["token"].Value;
                token ??= candidate;
                var redacted = "Token: " + TokenPlaceholder;
                lines.Add(redacted);
                entries.Add(new OutputEntry(OutputLevel.Info, redacted));
                continue;
            }
            if (trimmed.StartsWith("Token:", StringComparison.OrdinalIgnoreCase))
            {
                var redacted = TokenLineLooseRegex.Replace(trimmed, "$1" + TokenPlaceholder);
                lines.Add(redacted);
                entries.Add(new OutputEntry(OutputLevel.Info, redacted));
                continue;
            }

            var statusMatch = StatusLineRegex.Match(trimmed);
            if (statusMatch.Success)
            {
                var levelText = statusMatch.Groups["level"].Value;
                var message = statusMatch.Groups["message"].Value.Trim();
                var level = levelText switch
                {
                    "OK" => OutputLevel.Ok,
                    "WARN" => OutputLevel.Warn,
                    "FAIL" => OutputLevel.Fail,
                    _ => OutputLevel.Info,
                };
                if (level == OutputLevel.Fail)
                    failures.Add(message);
                var display = $"[{levelText}] {message}";
                lines.Add(display);
                entries.Add(new OutputEntry(level, message));
                continue;
            }

            var errorMatch = ErrorPrefixRegex.Match(trimmed);
            if (errorMatch.Success)
            {
                var message = errorMatch.Groups["message"].Value.Trim();
                if (message.Length == 0)
                    message = "Operazione non riuscita.";
                errors.Add(message);
                var display = "ERRORE: " + message;
                lines.Add(display);
                entries.Add(new OutputEntry(OutputLevel.Error, message));
                continue;
            }

            if (string.Equals(trimmed, "Installazione completata.", StringComparison.Ordinal))
                completed = true;
            if (string.Equals(trimmed, "Verifica post-installazione completata: OK.", StringComparison.Ordinal))
                verificationCompleted = true;

            var safeLine = SanitizeLine(trimmed, token);
            lines.Add(safeLine);
            entries.Add(new OutputEntry(OutputLevel.Info, safeLine));
        }

        foreach (var rawLine in SplitLines(stderr))
        {
            var trimmed = rawLine.Trim();
            if (trimmed.Length == 0)
                continue;
            var errorMatch = ErrorPrefixRegex.Match(trimmed);
            if (errorMatch.Success)
            {
                var message = errorMatch.Groups["message"].Value.Trim();
                if (message.Length == 0)
                    message = "Operazione non riuscita.";
                errors.Add(message);
                lines.Add("ERRORE: " + message);
                entries.Add(new OutputEntry(OutputLevel.Error, message));
                continue;
            }
            if (NoiseLineRegex.IsMatch(trimmed))
                continue;
            var safeLine = SanitizeLine(trimmed, token);
            errors.Add(safeLine);
            lines.Add("ERRORE: " + safeLine);
            entries.Add(new OutputEntry(OutputLevel.Error, safeLine));
        }

        if (!string.IsNullOrEmpty(token))
        {
            for (var i = 0; i < lines.Count; i++)
                lines[i] = Sanitize(lines[i], token);
            for (var i = 0; i < entries.Count; i++)
                entries[i] = entries[i] with { Message = Sanitize(entries[i].Message, token) };
            for (var i = 0; i < errors.Count; i++)
                errors[i] = Sanitize(errors[i], token);
            for (var i = 0; i < failures.Count; i++)
                failures[i] = Sanitize(failures[i], token);
        }

        return new ParsedOperationOutput
        {
            Entries = entries,
            Lines = lines,
            Token = token,
            Completed = completed,
            VerificationCompleted = verificationCompleted,
            Failures = failures,
            Errors = errors,
        };
    }

    public static ParsedOperationOutput ParseVerifyOutput(string? stdout, string? stderr)
        => ParseScriptOutput(stdout, stderr, expectToken: false);

    public static ParsedOperationOutput ParseInstallOutput(string? stdout, string? stderr)
        => ParseScriptOutput(stdout, stderr, expectToken: true);

    public static ParsedOperationOutput ParseUninstallOutput(string? stdout, string? stderr)
        => ParseScriptOutput(stdout, stderr, expectToken: false);

    public static ParsedOperationOutput ParseRotateTokenOutput(string? stdout, string? stderr)
    {
        var trimmed = (stdout ?? string.Empty).Trim();
        if (BareTokenRegex.IsMatch(trimmed))
        {
            var token = trimmed;
            var line = RotatedTokenLine;
            return new ParsedOperationOutput
            {
                Entries = new[] { new OutputEntry(OutputLevel.Ok, line) },
                Lines = new[] { line },
                Token = token,
                Completed = true,
                VerificationCompleted = false,
                Failures = Array.Empty<string>(),
                Errors = Array.Empty<string>(),
            };
        }

        var parsed = ParseScriptOutput(stdout, stderr, expectToken: false);
        return parsed;
    }

    public static ParsedOperationOutput ParsePanelCaOutput(string? output, int exitCode)
    {
        var entries = new List<OutputEntry>();
        var lines = new List<string>();
        var failures = new List<string>();
        var errors = new List<string>();
        var completed = false;
        var restartSeen = false;

        foreach (var rawLine in SplitLines(output))
        {
            var trimmed = rawLine.Trim();
            OutputLevel level;
            string message;
            if (trimmed.StartsWith("OK:", StringComparison.Ordinal))
            {
                level = OutputLevel.Ok;
                message = trimmed;
                completed = true;
            }
            else if (trimmed.StartsWith("ERRORE:", StringComparison.Ordinal))
            {
                level = OutputLevel.Error;
                message = trimmed;
                errors.Add(trimmed);
            }
            else if (trimmed.Contains("HomeCanvas riavviato:", StringComparison.Ordinal))
            {
                level = OutputLevel.Ok;
                message = trimmed;
                restartSeen = true;
            }
            else if (trimmed.Contains("riavvio di HomeCanvas saltato", StringComparison.OrdinalIgnoreCase) ||
                     trimmed.Contains("systemctl non disponibile", StringComparison.OrdinalIgnoreCase))
            {
                level = OutputLevel.Warn;
                message = trimmed;
                restartSeen = true;
            }
            else if (trimmed.StartsWith("Verifica catena openssl:", StringComparison.Ordinal) ||
                     trimmed.Contains("OK", StringComparison.Ordinal) && trimmed.Contains("openssl verify", StringComparison.Ordinal))
            {
                level = OutputLevel.Ok;
                message = trimmed;
            }
            else
            {
                level = OutputLevel.Info;
                message = trimmed;
            }
            lines.Add(trimmed);
            entries.Add(new OutputEntry(level, message));
        }

        if (exitCode != 0)
        {
            if (errors.Count == 0)
            {
                var generic = $"Comando SSH/SCP non riuscito (codice uscita {exitCode}).";
                errors.Add(generic);
                lines.Add("ERRORE: " + generic);
                entries.Add(new OutputEntry(OutputLevel.Error, generic));
            }
            completed = false;
        }

        return new ParsedOperationOutput
        {
            Entries = entries,
            Lines = lines,
            Token = null,
            Completed = completed,
            VerificationCompleted = restartSeen,
            Failures = failures,
            Errors = errors,
        };
    }
}
