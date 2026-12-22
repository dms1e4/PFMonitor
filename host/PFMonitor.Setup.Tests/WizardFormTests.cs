using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Windows.Forms;
using PFMonitor.Setup.Core;

namespace PFMonitor.Setup.Tests;

public class WizardFormTests
{
    private static T Field<T>(object target, string name)
        => (T)target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(target)!;

    private static void SetField(object target, string name, object? value)
        => target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(target, value);

    private static void Invoke(object target, string name, params object?[] args)
        => target.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(target, args);

    private static string? FindRepositoryRoot()
    {
        var current = AppContext.BaseDirectory;
        for (var i = 0; i < 10 && !string.IsNullOrEmpty(current); i++)
        {
            if (File.Exists(Path.Combine(current, "host", "install.ps1")) &&
                Directory.Exists(Path.Combine(current, "host", "PFMonitor.Setup")))
                return current;
            var parent = Directory.GetParent(current)?.FullName;
            if (string.IsNullOrEmpty(parent) || string.Equals(parent, current, StringComparison.OrdinalIgnoreCase))
                break;
            current = parent;
        }
        return null;
    }

    private static void RunOnSta(Action action, int timeoutSeconds = 90)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                error = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(timeoutSeconds)), "operazione STA bloccata");
        if (error is not null)
            throw new Xunit.Sdk.XunitException(error.ToString());
    }

    private static bool LogicalVisible(Control control)
    {
        var method = typeof(Control).GetMethod("GetState", BindingFlags.Instance | BindingFlags.NonPublic);
        if (method is null)
            return control.Visible;
        var parameter = method.GetParameters()[0].ParameterType;
        var flag = Enum.Parse(parameter, "Visible");
        for (Control? current = control; current is not null && current is not Form; current = current.Parent)
        {
            if (!(bool)method.Invoke(current, new[] { flag })!)
                return false;
        }
        return true;
    }

    private static void AssertTreeWithinParent(Control parent, string context)
    {
        foreach (Control child in parent.Controls)
        {
            if (!LogicalVisible(child))
                continue;
            Assert.True(child.Left >= -2 && child.Top >= -2 &&
                        child.Right <= parent.ClientSize.Width + 2 &&
                        child.Bottom <= parent.ClientSize.Height + 2,
                $"{context}: {child.GetType().Name} '{Short(child.Text)}' fuori dal contenitore {parent.GetType().Name} " +
                $"(child={child.Bounds}, parentClient={parent.ClientSize})");
            AssertTreeWithinParent(child, context);
        }
    }

    private static string Short(string? text)
        => string.IsNullOrEmpty(text) ? "" : text.Length <= 40 ? text.Replace("\r", " ").Replace("\n", " ") : text[..40].Replace("\r", " ").Replace("\n", " ") + "…";

    private static void AssertNoTextClipping(Control root, string context)
    {
        foreach (Control child in root.Controls)
        {
            if (!LogicalVisible(child))
                continue;
            if (child is Label label && !string.IsNullOrEmpty(label.Text))
            {
                var measured = TextRenderer.MeasureText(label.Text, label.Font, new Size(Math.Max(1, label.Width), int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                Assert.True(measured.Height <= label.Height + 4,
                    $"{context}: Label tagliata in altezza '{Short(label.Text)}' (measured={measured.Width}x{measured.Height}, bounds={label.Bounds}, font={label.Font.Size}pt)");
                Assert.True(measured.Width <= label.Width + 4,
                    $"{context}: Label tagliata in larghezza '{Short(label.Text)}' (measured={measured.Width}x{measured.Height}, bounds={label.Bounds}, font={label.Font.Size}pt)");
            }
            else if (child is WizardButton button && LogicalVisible(button))
            {
                var needed = button.MeasureContentWidth();
                Assert.True(button.Width + 2 >= needed,
                    $"{context}: pulsante '{button.Text}' troppo stretto (needed={needed}, width={button.Width}, font={button.Font.Size}pt)");
            }
            else if (child is RadioButton radio && LogicalVisible(radio) && !string.IsNullOrEmpty(radio.Text))
            {
                var measured = TextRenderer.MeasureText(radio.Text, radio.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                var glyph = (int)Math.Round(radio.Font.Height * 1.4);
                Assert.True(measured.Width + glyph <= radio.Width + 4,
                    $"{context}: RadioButton '{radio.Text}' tagliato (measured={measured.Width}, width={radio.Width}, font={radio.Font.Size}pt)");
            }
            else if (child is WizardStepItem step && LogicalVisible(step))
            {
                var needed = step.MeasureHeight(step.Width);
                Assert.True(needed <= step.Height + 4,
                    $"{context}: passo '{Short(step.TitleText)}' tagliato (needed={needed}, height={step.Height})");
            }
            else if (child is WizardCheckBox check && LogicalVisible(check))
            {
                var needed = check.MeasureHeight(check.Width);
                Assert.True(needed <= check.Height + 4,
                    $"{context}: CheckBox '{Short(check.Text)}' tagliata (needed={needed}, height={check.Height})");
            }
            AssertNoTextClipping(child, context);
        }
    }

    private static void ForcePaint(Control control)
    {
        using var bitmap = new Bitmap(Math.Max(1, control.Width), Math.Max(1, control.Height));
        using var graphics = Graphics.FromImage(bitmap);
        var method = control.GetType().GetMethod("OnPaint", BindingFlags.Instance | BindingFlags.NonPublic);
        if (method is not null)
        {
            method.Invoke(control, new object[] { new PaintEventArgs(graphics, new Rectangle(0, 0, control.Width, control.Height)) });
        }
        else
        {
            control.DrawToBitmap(bitmap, new Rectangle(0, 0, control.Width, control.Height));
        }
    }

    [Fact]
    public void WizardForm_Costruzione_Layout_Accessibilita()
    {
        var root = FindRepositoryRoot();
        Assert.NotNull(root);
        RunOnSta(() =>
        {
            using var form = new WizardForm(root!);
            form.CreateControl();
            form.PerformLayout();

            Assert.Contains("PFMonitor Setup", form.Text, StringComparison.Ordinal);
            Assert.Equal(1180, form.ClientSize.Width);
            Assert.True(form.ClientSize.Height >= 800);
            var contentHost = Field<Panel>(form, "_contentHost");
            Assert.Equal(form.ClientSize.Width, contentHost.Width);
            Assert.True(contentHost.Height > 500, $"altezza contenuto inattesa: {contentHost.Height}");
            var stepper = Field<WizardStepper>(form, "_stepper");
            Assert.Equal(8, stepper.Labels.Count);
            Assert.Equal(0, stepper.CurrentIndex);
            Assert.Equal("Passo 1 di 8: Prerequisiti", stepper.AccessibleName);
            var pill = Field<ServiceStatusPill>(form, "_servicePill");
            Assert.False(string.IsNullOrWhiteSpace(pill.AccessibleName));

            // I suggerimenti sul token sono visibili per intero e dentro le rispettive card.
            var longestHint = "Token disponibile solo in questa sessione, mascherato: premere 'Copia token' e incollarlo nel widget. Non viene salvato in log, file o riepiloghi.";
            foreach (var fieldName in new[] { "_tokenHintLabel", "_nextTokenHintLabel", "_maintTokenHintLabel" })
            {
                var hint = Field<Label>(form, fieldName);
                var measured = TextRenderer.MeasureText(longestHint, hint.Font, new Size(hint.Width, int.MaxValue), TextFormatFlags.WordBreak);
                Assert.True(measured.Height <= hint.Height + 2,
                    $"{fieldName}: testo token tagliato in altezza (measured={measured.Width}x{measured.Height}, label={hint.Width}x{hint.Height})");
                Assert.True(measured.Width <= hint.Width + 2,
                    $"{fieldName}: testo token tagliato in larghezza (measured={measured.Width}x{measured.Height}, label={hint.Width}x{hint.Height})");
                Assert.True(hint.Right <= hint.Parent!.ClientSize.Width + 2 && hint.Bottom <= hint.Parent.ClientSize.Height + 2,
                    $"{fieldName}: suggerimento fuori dalla card (label={hint.Bounds}, card={hint.Parent.ClientSize})");
            }

            var fingerprintBox = Field<TextBox>(form, "_fingerprintBox");
            Assert.True(fingerprintBox.ReadOnly);
            Assert.Equal(string.Empty, fingerprintBox.Text);
            var copyFingerprintButton = Field<WizardButton>(form, "_copyFingerprintButton");
            Assert.Equal("Copia impronta", copyFingerprintButton.Text);
            Assert.False(copyFingerprintButton.Enabled);
            Assert.Equal(WizardStrings.FingerprintCardTitle, Field<Label>(form, "_fingerprintTitleLabel").Text);
            Assert.Equal(WizardStrings.AccessibleFingerprint, fingerprintBox.AccessibleName);

            var downloadButton = Field<WizardButton>(form, "_downloadPawnIoButton");
            Assert.Equal("Scarica installer ufficiale 2.2.0...", downloadButton.Text);
            Assert.False(downloadButton.Enabled);
            var installRadio = Field<RadioButton>(form, "_pawnIoInstallRadio");
            installRadio.Checked = true;
            Assert.True(downloadButton.Enabled, "pulsante download abilitato solo scegliendo Installa PawnIO");
            var downloadStatus = Field<Label>(form, "_pawnIoDownloadStatusLabel");
            Assert.Contains("senza azione e conferma esplicita", downloadStatus.Text);
            var pawnIoPanel = Field<Panel>(form, "_pawnIoInstallPanel");
            foreach (Control control in pawnIoPanel.Controls)
            {
                Assert.True(control.Right <= pawnIoPanel.ClientSize.Width + 2,
                    $"controllo {control.GetType().Name} oltre il bordo destro del pannello PawnIO: Right={control.Right}, PanelWidth={pawnIoPanel.ClientSize.Width}, Text={control.Text}");
                Assert.True(control.Bottom <= pawnIoPanel.ClientSize.Height + 2,
                    $"controllo {control.GetType().Name} oltre il bordo inferiore del pannello PawnIO: Bottom={control.Bottom}, PanelHeight={pawnIoPanel.ClientSize.Height}, Text={control.Text}");
            }

            // Ogni pagina: layout, scrolling e nessun controllo/testo tagliato.
            var pages = Field<WizardPage[]>(form, "_pages");
            for (var i = 0; i < pages.Length; i++)
            {
                Invoke(form, "ShowPage", i);
                form.PerformLayout();
                var page = pages[i];
                Assert.True(LogicalVisible(page), $"pagina {i} non visibile dopo ShowPage");
                Assert.Equal(0, page.ScrollOffset);
                page.Relayout();
                Assert.True(page.Content.Width <= page.ClientSize.Width + 2, $"contenuto pagina {i} più largo della pagina: {page.Content.Width} > {page.ClientSize.Width}");
                Assert.True(page.Content.Height > 0);
                Assert.True(page.Content.Left >= 0 && page.Content.Right <= page.ClientSize.Width + 2);
                AssertTreeWithinParent(page.Content, $"pagina {i} @100%");
                AssertNoTextClipping(page.Content, $"pagina {i} @100%");
                ForcePaint(page);
            }

            // Accessibilità: ogni controllo interattivo ha un nome accessibile e un ordine di tabulazione.
            foreach (var page in pages)
            {
                foreach (var control in AllControls(page.Content))
                {
                    if (control is ButtonBase or TextBoxBase or ComboBox or NumericUpDown or LinkLabel)
                    {
                        Assert.True(!string.IsNullOrWhiteSpace(control.AccessibleName) || !string.IsNullOrWhiteSpace(control.Text),
                            $"controllo interattivo senza nome accessibile: {control.GetType().Name}");
                    }
                }
                AssertUniqueTabIndexes(page.Content);
            }

            // Ordine di tabulazione visivo (alto->basso, sinistra->destra).
            Invoke(form, "ShowPage", 1);
            form.PerformLayout();
            var configPage = pages[1];
            configPage.Relayout();
            var focusables = AllControls(configPage.Content).Where(c => c.TabStop && (c is ButtonBase or TextBoxBase or ComboBox or NumericUpDown or LinkLabel)).ToList();
            Assert.NotEmpty(focusables);
            var inTabOrder = CollectTabOrder(configPage.Content);
            Assert.NotEmpty(inTabOrder);
            Assert.Contains(inTabOrder, c => ReferenceEquals(c, Field<TextBox>(form, "_panelIpBox")));
            Invoke(form, "ShowPage", 2);
            form.PerformLayout();
            pages[2].Relayout();
            var pawnFocusables = CollectTabOrder(pages[2].Content);
            Assert.NotEmpty(pawnFocusables);
            Assert.Contains(pawnFocusables, c => ReferenceEquals(c, installRadio));
            var installCard = Field<WizardCard>(form, "_pawnIoInstallCard");
            var skippedRadio = Field<RadioButton>(form, "_pawnIoSkippedRadio");
            var skippedCard = Field<WizardCard>(form, "_pawnIoSkippedCard");
            Assert.Same(installCard, installRadio.Parent);
            Assert.Same(skippedCard, skippedRadio.Parent);
            Assert.True(LogicalVisible(installRadio) && LogicalVisible(skippedRadio), "radio PawnIO visibili");
        });
    }

    private static IEnumerable<Control> AllControls(Control root)
    {
        foreach (Control child in root.Controls)
        {
            yield return child;
            foreach (var nested in AllControls(child))
                yield return nested;
        }
    }

    private static void AssertUniqueTabIndexes(Control container)
    {
        var focusable = container.Controls.Cast<Control>().Where(c => c.TabStop).ToList();
        if (focusable.Count > 0)
        {
            var indexes = focusable.Select(c => c.TabIndex).ToList();
            Assert.Equal(indexes.Count, indexes.Distinct().Count());
        }
        foreach (Control child in container.Controls)
            AssertUniqueTabIndexes(child);
    }

    private static List<Control> CollectTabOrder(Control container)
    {
        var result = new List<Control>();
        foreach (Control child in container.Controls.Cast<Control>().OrderBy(c => c.TabIndex))
        {
            if (child is ButtonBase or TextBoxBase or ComboBox or NumericUpDown or LinkLabel)
            {
                if (child.TabStop)
                    result.Add(child);
            }
            else
            {
                result.AddRange(CollectTabOrder(child));
            }
        }
        return result;
    }

    [Fact]
    public void WizardForm_Dpi150E200_Minimo_SenzaOverflow()
    {
        var root = FindRepositoryRoot();
        Assert.NotNull(root);
        foreach (var scale in new[] { 1.5f, 2.0f })
        {
            RunOnSta(() =>
            {
                using var form = new WizardForm(root!);
                form.CreateControl();
                form.PerformLayout();
                form.SetTestScale(scale);
                // La dimensione minima logica (760x500) viene scalata con il DPI; sui display piccoli Windows può limitarla
                // alla dimensione massima tracciabile (es. runner CI 1024x768), quindi testiamo anche quel caso.
                Assert.True(form.MinimumSize.Width >= 760, "larghezza minima non scalata");
                Assert.True(form.MinimumSize.Height >= 500, "altezza minima non scalata");
                form.Size = new Size(Math.Min(form.MinimumSize.Width, 1022), Math.Min(form.MinimumSize.Height, 740));
                form.PerformLayout();
                var pages = Field<WizardPage[]>(form, "_pages");
                for (var i = 0; i < pages.Length; i++)
                {
                    Invoke(form, "ShowPage", i);
                    form.PerformLayout();
                    var page = pages[i];
                    page.Relayout();
                    Assert.Equal(0, page.ScrollOffset);
                    Assert.True(page.Content.Width <= page.ClientSize.Width + 2, $"{scale * 100:F0}% pagina {i}: contenuto {page.Content.Width} > pagina {page.ClientSize.Width}");
                    AssertTreeWithinParent(page.Content, $"pagina {i} @{scale * 100:F0}% min");
                    AssertNoTextClipping(page.Content, $"pagina {i} @{scale * 100:F0}% min");
                    ForcePaint(page);
                }
            }, 120);
        }
    }

    [Fact]
    public void Palette_ContrastoWCAG_AA()
    {
        var textPairs = new (string Name, Color Fore, Color Back)[]
        {
            ("TextPrimary/Surface", WizardTheme.TextPrimary, WizardTheme.Surface),
            ("TextPrimary/WindowBack", WizardTheme.TextPrimary, WizardTheme.WindowBack),
            ("TextPrimary/SurfaceSubtle", WizardTheme.TextPrimary, WizardTheme.SurfaceSubtle),
            ("TextPrimary/InfoBack", WizardTheme.TextPrimary, WizardTheme.InfoBack),
            ("TextPrimary/SuccessBack", WizardTheme.TextPrimary, WizardTheme.SuccessBack),
            ("TextPrimary/WarningBack", WizardTheme.TextPrimary, WizardTheme.WarningBack),
            ("TextPrimary/ErrorBack", WizardTheme.TextPrimary, WizardTheme.ErrorBack),
            ("TextSecondary/Surface", WizardTheme.TextSecondary, WizardTheme.Surface),
            ("TextSecondary/WindowBack", WizardTheme.TextSecondary, WizardTheme.WindowBack),
            ("TextSecondary/SurfaceSubtle", WizardTheme.TextSecondary, WizardTheme.SurfaceSubtle),
            ("TextSecondary/InfoBack", WizardTheme.TextSecondary, WizardTheme.InfoBack),
            ("TextSecondary/SuccessBack", WizardTheme.TextSecondary, WizardTheme.SuccessBack),
            ("TextSecondary/WarningBack", WizardTheme.TextSecondary, WizardTheme.WarningBack),
            ("TextSecondary/ErrorBack", WizardTheme.TextSecondary, WizardTheme.ErrorBack),
            ("Accent/Surface", WizardTheme.Accent, WizardTheme.Surface),
            ("Accent/WindowBack", WizardTheme.Accent, WizardTheme.WindowBack),
            ("White/Accent", Color.White, WizardTheme.Accent),
            ("White/AccentHover", Color.White, WizardTheme.AccentHover),
            ("White/AccentPressed", Color.White, WizardTheme.AccentPressed),
            ("White/Error", Color.White, WizardTheme.Error),
            ("White/ErrorHover", Color.White, WizardTheme.ErrorHover),
            ("White/ErrorPressed", Color.White, WizardTheme.ErrorPressed),
            ("Error/ErrorBack", WizardTheme.Error, WizardTheme.ErrorBack),
            ("SuccessText/SuccessBack", WizardTheme.SuccessText, WizardTheme.SuccessBack),
            ("WarningText/WarningBack", WizardTheme.WarningText, WizardTheme.WarningBack),
            ("ErrorText/ErrorBack", WizardTheme.ErrorText, WizardTheme.ErrorBack),
            ("InfoText/InfoBack", WizardTheme.InfoText, WizardTheme.InfoBack),
            ("HeaderText/HeaderBack", WizardTheme.HeaderText, WizardTheme.HeaderBack),
            ("HeaderSubtle/HeaderBack", WizardTheme.HeaderSubtle, WizardTheme.HeaderBack),
            ("HeaderText/HeaderPillBack", WizardTheme.HeaderText, WizardTheme.HeaderPillBack),
            ("Warning/Surface", WizardTheme.Warning, WizardTheme.Surface),
            ("Error/Surface", WizardTheme.Error, WizardTheme.Surface),
            ("Success/Surface", WizardTheme.Success, WizardTheme.Surface),
        };
        var uiPairs = new (string Name, Color First, Color Second)[]
        {
            ("ControlBorder/Surface", WizardTheme.ControlBorder, WizardTheme.Surface),
            ("ControlBorder/WindowBack", WizardTheme.ControlBorder, WizardTheme.WindowBack),
            ("ControlBorderHover/Surface", WizardTheme.ControlBorderHover, WizardTheme.Surface),
            ("Accent/Surface (focus)", WizardTheme.Accent, WizardTheme.Surface),
            ("Accent/WindowBack (focus)", WizardTheme.Accent, WizardTheme.WindowBack),
        };
        foreach (var kind in new[] { BadgeKind.Required, BadgeKind.Choice, BadgeKind.Action, BadgeKind.Optional, BadgeKind.Recommended })
        {
            var (back, fore, _) = WizardTheme.BannerColors(kind);
            textPairs = textPairs.Append(($"Badge {kind} testo", fore, back)).ToArray();
        }
        foreach (var (name, fore, back) in textPairs)
        {
            var ratio = WizardTheme.ContrastRatio(fore, back);
            Assert.True(ratio >= 4.5, $"{name}: contrasto {ratio:F2}:1 < 4.5:1");
        }
        foreach (var (name, first, second) in uiPairs)
        {
            var ratio = WizardTheme.ContrastRatio(first, second);
            Assert.True(ratio >= 3.0, $"{name}: contrasto UI {ratio:F2}:1 < 3:1");
        }
    }

    [Fact]
    public void WizardDialog_DefaultSicuro_Layout_Accessibilita()
    {
        RunOnSta(() =>
        {
            using var confirm = new WizardDialog(
                "Conferma installazione PawnIO",
                "Installare PawnIO 2.2.0?",
                "Messaggio di prova con conseguenze chiare.",
                "File: C:\\demo\\PawnIO_setup.exe\nSHA-256: abcdef",
                "Installa PawnIO",
                "Annulla",
                confirmMode: true,
                WizardDialogKind.Info,
                destructive: false);
            Assert.True(confirm.ConfirmMode);
            Assert.True(confirm.InvokeDefault, "Invio/Esc devono attivare Annulla");
            Assert.Equal("Annulla", confirm.CancelButtonControl.Text);
            Assert.Equal("Installa PawnIO", confirm.ConfirmButtonControl.Text);
            Assert.Equal(WizardButtonKind.Primary, confirm.ConfirmButtonControl.Kind);
            Assert.NotNull(confirm.DetailsFrame);
            var details = Field<TextBox>(confirm, "_detailsBox");
            Assert.True(details.ReadOnly);
            Assert.False(string.IsNullOrWhiteSpace(details.AccessibleName));
            confirm.CreateControl();
            confirm.PerformLayout();
            AssertTreeWithinParent(confirm, "dialog conferma");
            AssertNoTextClipping(confirm, "dialog conferma");
            ForcePaint(confirm.ConfirmButtonControl);
            ForcePaint(confirm.CancelButtonControl);

            using var destructive = new WizardDialog(
                "Disinstalla host",
                "Disinstallare l'host HomeCanvasPcStats?",
                "Verranno rimossi servizio e regola firewall.",
                null,
                "Disinstalla",
                "Annulla",
                confirmMode: true,
                WizardDialogKind.Warning,
                destructive: true);
            Assert.True(destructive.InvokeDefault);
            Assert.Equal(WizardButtonKind.DangerFilled, destructive.ConfirmButtonControl.Kind);

            using var info = new WizardDialog(
                "PawnIO",
                "PawnIO",
                "Messaggio informativo.",
                null,
                "Chiudi",
                null,
                confirmMode: false,
                WizardDialogKind.Info,
                destructive: false);
            Assert.False(info.ConfirmMode);
            Assert.False(info.ConfirmButtonControl.Visible);
            Assert.Equal("Chiudi", info.CancelButtonControl.Text);
            Assert.True(info.InvokeDefault);
        });
    }

    [Fact]
    public void ControlliCustom_PaintEStati_SenzaEccezioni()
    {
        RunOnSta(() =>
        {
            using var host = new Form { ClientSize = new Size(900, 700), Font = WizardTheme.BodyFont };
            var card = new WizardCard { Bounds = new Rectangle(10, 10, 600, 300), BorderColor = WizardTheme.Accent };
            host.Controls.Add(card);
            var button = new WizardButton { Text = "Installa / aggiorna host", Kind = WizardButtonKind.Primary, Bounds = new Rectangle(20, 20, 240, 40), BackColor = WizardTheme.Surface };
            var danger = new WizardButton { Text = "Disinstalla host (uninstall.ps1)...", Kind = WizardButtonKind.DangerOutline, Bounds = new Rectangle(20, 70, 280, 40), BackColor = WizardTheme.Surface };
            var link = new WizardButton { Text = "Mostra dettagli tecnici e log sanificato", Kind = WizardButtonKind.Link, LeftAlign = true, Glyph = ButtonGlyph.ChevronRight, Bounds = new Rectangle(20, 120, 400, 38), BackColor = WizardTheme.Surface };
            var banner = new StatusBanner { Font = WizardTheme.BodyFont, Bounds = new Rectangle(20, 170, 540, 70) };
            banner.Set(BannerKind.Warning, "Attenzione", "Messaggio di prova con testo lungo per verificare il ritorno a capo e l'altezza misurata.");
            banner.Height = banner.MeasureHeight(banner.Width);
            var row = new ChecklistRow { Font = WizardTheme.BodyFont, Bounds = new Rectangle(20, 250, 540, 40) };
            row.Set(RowState.Ok, "Pacchetto e script", "File obbligatori presenti.");
            row.Height = row.MeasureHeight(row.Width);
            card.Controls.AddRange(new Control[] { button, danger, link, banner, row });

            var pill = new ServiceStatusPill { Font = WizardTheme.SmallBoldFont, Bounds = new Rectangle(650, 20, 220, 32) };
            var mark = new BrandMark { Bounds = new Rectangle(650, 70, 42, 42) };
            var stepper = new WizardStepper(WizardStrings.StepLabels) { Font = WizardTheme.SmallFont, Bounds = new Rectangle(0, 350, 1100, 62) };
            var check = new WizardCheckBox { Text = WizardStrings.ConfigTokenCheck, Font = WizardTheme.BodyFont, Bounds = new Rectangle(650, 120, 230, 60), BackColor = WizardTheme.Surface };
            check.Height = check.MeasureHeight(check.Width);
            check.Checked = false;
            typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(check, new object[] { EventArgs.Empty });
            Assert.True(check.Checked, "WizardCheckBox: click da tastiera/mouse attiva la casella");
            check.Checked = false;
            host.Controls.AddRange(new Control[] { pill, mark, stepper, check });

            host.CreateControl();
            host.PerformLayout();
            foreach (var control in new Control[] { card, button, danger, link, banner, row, pill, mark, check })
                ForcePaint(control);

            foreach (var state in new[] { ServicePillState.Running, ServicePillState.Stopped, ServicePillState.NotInstalled, ServicePillState.Unknown })
            {
                pill.SetState(state);
                Assert.False(string.IsNullOrWhiteSpace(pill.StatusText));
                Assert.Equal(pill.StatusText, pill.AccessibleName);
                ForcePaint(pill);
            }

            ForcePaint(stepper);
            Assert.False(stepper.IsCompact, "a 1100px lo stepper deve mostrare tutte le etichette");
            stepper.Bounds = new Rectangle(0, 350, 360, 62);
            ForcePaint(stepper);
            Assert.True(stepper.IsCompact, "a 360px lo stepper deve passare alla modalità compatta");
            stepper.CurrentIndex = 3;
            Assert.Equal("Passo 4 di 8: Installazione", stepper.AccessibleName);
            ForcePaint(stepper);
        });
    }

    [Fact]
    public void WizardForm_Pagine_Flusso_Navigazione()
    {
        var root = FindRepositoryRoot();
        Assert.NotNull(root);
        RunOnSta(() =>
        {
            using var form = new WizardForm(root!);
            form.CreateControl();
            form.PerformLayout();
            var pages = Field<WizardPage[]>(form, "_pages");
            var stepper = Field<WizardStepper>(form, "_stepper");
            var title = Field<Label>(form, "_headerTitleLabel");
            var next = Field<WizardButton>(form, "_nextButton");
            var back = Field<WizardButton>(form, "_backButton");
            for (var i = 0; i < pages.Length; i++)
            {
                Invoke(form, "ShowPage", i);
                form.PerformLayout();
                Assert.Equal(i, form.CurrentPage);
                Assert.Equal(WizardStrings.PageTitles[i], title.Text);
                Assert.Equal(WizardStrings.PageSubtitles[i], Field<Label>(form, "_headerSubtitleLabel").Text);
                Assert.Equal(i, stepper.CurrentIndex);
                Assert.True(LogicalVisible(pages[i]));
                if (i == 0)
                    Assert.False(back.Enabled);
                else
                    Assert.True(back.Enabled);
                if (i == 5)
                    Assert.Equal(WizardStrings.NextStepsNextButton, next.Text);
                else if (i == 6)
                    Assert.Equal(WizardStrings.NextMaintenance, next.Text);
                else if (i == 7)
                    Assert.Equal(WizardStrings.Close, next.Text);
                else
                    Assert.Equal(WizardStrings.Next, next.Text);
            }
            Invoke(form, "ShowPage", 0);
            Assert.Equal(WizardStrings.WindowTitle, form.Text);
        });
    }

    [Fact]
    public void WizardForm_TokenPresentazione_Mascherata_SenzaLog()
    {
        var root = FindRepositoryRoot();
        Assert.NotNull(root);
        RunOnSta(() =>
        {
            using var form = new WizardForm(root!);
            form.CreateControl();
            form.PerformLayout();
            var vault = Field<TokenVault>(form, "_tokenVault");
            const string demoToken = "DEMO-ONLY-NOT-A-REAL-TOKEN-0123456789";
            vault.Set(demoToken);
            Invoke(form, "UpdateTokenPresentation", Field<TextBox>(form, "_tokenBox"), Field<WizardButton>(form, "_copyTokenButton"), Field<Label>(form, "_tokenHintLabel"));
            Invoke(form, "RefreshNextStepsPage");
            Invoke(form, "RefreshMaintenancePage");
            foreach (var boxName in new[] { "_tokenBox", "_nextTokenBox", "_maintTokenBox" })
            {
                var box = Field<TextBox>(form, boxName);
                Assert.Equal(vault.MaskedDisplay, box.Text);
                Assert.DoesNotContain(demoToken, box.Text, StringComparison.Ordinal);
                Assert.True(box.ReadOnly);
            }
            Assert.True(Field<WizardButton>(form, "_copyTokenButton").Enabled);
            Assert.DoesNotContain(demoToken, Field<TextBox>(form, "_installLogBox").Text, StringComparison.Ordinal);
            Assert.DoesNotContain(demoToken, Field<TextBox>(form, "_prereqBox").Text, StringComparison.Ordinal);
            Assert.DoesNotContain(demoToken, Field<TextBox>(form, "_maintLogBox").Text, StringComparison.Ordinal);
            Assert.DoesNotContain(demoToken, Field<Label>(form, "_tokenHintLabel").Text, StringComparison.Ordinal);
        });
    }

    private static (int Top, int Left) AbsolutePosition(Control control, Control root)
    {
        var top = 0;
        var left = 0;
        Control? current = control;
        while (current is not null && current != root)
        {
            top += current.Top;
            left += current.Left;
            current = current.Parent;
        }
        return (top, left);
    }

    private static bool IsInteractiveFocusable(Control control)
        => control.TabStop && control.Enabled && LogicalVisible(control) &&
           control is ButtonBase or TextBoxBase or ComboBox or NumericUpDown or LinkLabel;

    private static List<Control> TabOrderSnapshot(Control container)
    {
        var result = new List<Control>();
        foreach (Control child in container.Controls.Cast<Control>().OrderBy(c => c.TabIndex))
        {
            if (child is ButtonBase or TextBoxBase or ComboBox or NumericUpDown or LinkLabel)
            {
                if (IsInteractiveFocusable(child))
                    result.Add(child);
            }
            else
            {
                result.AddRange(TabOrderSnapshot(child));
            }
        }
        return result;
    }

    [Fact]
    public void WizardForm_OgniPagina_TabOrder_SegueOrdineVisivo()
    {
        var root = FindRepositoryRoot();
        Assert.NotNull(root);
        RunOnSta(() =>
        {
            using var form = new WizardForm(root!);
            form.CreateControl();
            form.PerformLayout();
            var pages = Field<WizardPage[]>(form, "_pages");
            for (var i = 0; i < pages.Length; i++)
            {
                Invoke(form, "ShowPage", i);
                form.PerformLayout();
                var page = pages[i];
                page.Relayout();
                var order = TabOrderSnapshot(page.Content);
                Assert.NotEmpty(order);
                for (var n = 1; n < order.Count; n++)
                {
                    var previous = AbsolutePosition(order[n - 1], page.Content);
                    var current = AbsolutePosition(order[n], page.Content);
                    // Stessa riga (allineamenti verticali diversi entro il padding) ordinata da sinistra a destra, altrimenti riga successiva.
                    var sameRow = Math.Abs(current.Top - previous.Top) <= 20;
                    var inVisualOrder = sameRow ? current.Left >= previous.Left : current.Top > previous.Top;
                    Assert.True(inVisualOrder,
                        $"pagina {i}: ordine Tab non visivo tra '{Short(order[n - 1].Text)}' {previous} e '{Short(order[n].Text)}' {current}");
                }
            }

            // Controlli attesi nell'ordine della pagina Configurazione.
            Invoke(form, "ShowPage", 1);
            form.PerformLayout();
            pages[1].Relayout();
            var configOrder = TabOrderSnapshot(pages[1].Content);
            Assert.Same(Field<WizardButton>(form, "_checkConfigButton"), configOrder[0]);
            Assert.Same(Field<TextBox>(form, "_panelIpBox"), configOrder[1]);
            Assert.Same(Field<ComboBox>(form, "_listenCombo"), configOrder[2]);
            Assert.Same(Field<TextBox>(form, "_panelUserBox"), configOrder[3]);
            Assert.Same(Field<NumericUpDown>(form, "_portNumeric"), configOrder[4]);
            Assert.Same(Field<WizardCheckBox>(form, "_generateTokenCheck"), configOrder[5]);

            // Pagina 3: radio di scelta prima dei controlli del pannello selezionato.
            Invoke(form, "ShowPage", 2);
            form.PerformLayout();
            pages[2].Relayout();
            var installRadio = Field<RadioButton>(form, "_pawnIoInstallRadio");
            installRadio.Checked = true;
            form.PerformLayout();
            pages[2].Relayout();
            var pawnOrder = TabOrderSnapshot(pages[2].Content);
            var radioIndex = pawnOrder.IndexOf(installRadio);
            var downloadIndex = pawnOrder.IndexOf(Field<WizardButton>(form, "_downloadPawnIoButton"));
            Assert.True(radioIndex >= 0 && downloadIndex > radioIndex, "il radio di scelta precede i controlli del pannello PawnIO");
        });
    }

    [Fact]
    public void WizardForm_ConfigInvalida_ErroriVisibili_ERecupero()
    {
        var root = FindRepositoryRoot();
        Assert.NotNull(root);
        RunOnSta(() =>
        {
            using var form = new WizardForm(root!);
            form.CreateControl();
            form.PerformLayout();
            Invoke(form, "ShowPage", 1);
            form.PerformLayout();
            var pages = Field<WizardPage[]>(form, "_pages");
            pages[1].Relayout();

            // Configurazione demo valida con snapshot di rete iniettato.
            var demoSnapshot = new NetworkSnapshot(new[] { new NetworkAddressInfo("192.168.1.50", 12, "Ethernet demo", "Private", true) });
            SetField(form, "_networkSnapshot", demoSnapshot);
            Field<TextBox>(form, "_panelIpBox").Text = "192.168.1.20";
            var listen = Field<ComboBox>(form, "_listenCombo");
            listen.Items.Clear();
            listen.Items.Add("192.168.1.50");
            listen.Text = "192.168.1.50";
            Field<TextBox>(form, "_panelUserBox").Text = "pi";
            Field<NumericUpDown>(form, "_portNumeric").Value = 8765;
            Invoke(form, "EvaluateConfig", false);
            var rows = Field<ChecklistRow>(form, "_networkCheckRow");
            Assert.Equal(WizardStrings.ConfigNetworkCheckOkTitle, rows.TitleText);

            // Riquadro reti in evidenza e ricontrollo esplicito con conferma visiva.
            var networkCard = Field<WizardCard>(form, "_configNetworkCard");
            Assert.Equal(WizardTheme.InfoBack, networkCard.BackColor);
            Assert.Equal(WizardTheme.AccentBorder, networkCard.BorderColor);
            var probe = Field<WindowsSystemProbe>(form, "_probe");
            var realSnapshot = probe.GetNetworkSnapshot();
            var realAddress = realSnapshot.Addresses
                .Where(a => a.AdapterUp && SetupInputRules.IsPrivateIPv4(a.IpAddress)
                    && string.Equals(a.NetworkCategory, "Private", StringComparison.OrdinalIgnoreCase))
                .Select(a => a.IpAddress.Trim()).Distinct().FirstOrDefault()
                ?? realSnapshot.Addresses
                    .Where(a => a.AdapterUp && SetupInputRules.IsPrivateIPv4(a.IpAddress))
                    .Select(a => a.IpAddress.Trim()).Distinct().FirstOrDefault();
            if (realAddress is not null)
            {
                var port = new[] { 8765, 18765, 28765, 38765, 47654, 57654 }
                    .FirstOrDefault(p => !probe.IsPortOccupiedByOtherProcess(realAddress, p));
                if (port == 0)
                    port = 65534;
                Field<TextBox>(form, "_panelIpBox").Text = realAddress == "10.0.0.254" ? "10.0.0.253" : "10.0.0.254";
                listen.Items.Clear();
                listen.Items.Add(realAddress);
                listen.Text = realAddress;
                Field<NumericUpDown>(form, "_portNumeric").Value = port;
                Invoke(form, "EvaluateConfig", false);
                typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(Field<WizardButton>(form, "_checkConfigButton"), new object[] { EventArgs.Empty });
                var preflight = Field<PreflightResult>(form, "_preflight");
                rows = Field<ChecklistRow>(form, "_networkCheckRow");
                if (preflight.CanProceed)
                {
                    Assert.Equal(WizardStrings.FooterNetworkCheckOk, Field<Label>(form, "_footerStatusLabel").Text);
                    Assert.Equal(preflight.Warnings.Count > 0 ? RowState.Warning : RowState.Ok, rows.State);
                }
                else
                {
                    Assert.Equal(WizardStrings.FooterNetworkCheckFailed, Field<Label>(form, "_footerStatusLabel").Text);
                    Assert.Equal(RowState.Error, rows.State);
                }
            }
            else
            {
                Invoke(form, "RefreshNetworkAndEvaluate");
            }

            // Ripristino dello stato demo per i test successivi.
            SetField(form, "_networkSnapshot", demoSnapshot);
            Field<TextBox>(form, "_panelIpBox").Text = "192.168.1.20";
            listen.Items.Clear();
            listen.Items.Add("192.168.1.50");
            listen.Text = "192.168.1.50";
            Field<TextBox>(form, "_panelUserBox").Text = "pi";
            Field<NumericUpDown>(form, "_portNumeric").Value = 8765;
            Invoke(form, "EvaluateConfig", false);
            rows = Field<ChecklistRow>(form, "_networkCheckRow");
            Assert.Equal(RowState.Ok, rows.State);

            // IP mancante: errore visibile, campo evidenziato, Avanti disabilitato.
            Field<TextBox>(form, "_panelIpBox").Text = string.Empty;
            Invoke(form, "EvaluateConfig", false);
            Assert.Equal(RowState.Error, rows.State);
            Assert.Equal(WizardStrings.ConfigNetworkCheckErrorTitle, rows.TitleText);
            Assert.True(Field<FieldFrame>(form, "_panelIpFrame").ShowError);
            Assert.False(Field<WizardButton>(form, "_nextButton").Enabled);
            var rowHeight = rows.MeasureHeight(rows.Width);
            Assert.True(rows.Height >= rowHeight, "riga errore deve avere altezza misurata");

            // Ripristino.
            Field<TextBox>(form, "_panelIpBox").Text = "192.168.1.20";
            Invoke(form, "EvaluateConfig", false);
            Assert.Equal(RowState.Ok, rows.State);
            Assert.True(Field<WizardButton>(form, "_nextButton").Enabled);

            // Il banner "Cosa devi fare ora" e' visibile subito in cima alla pagina anche a mezzo schermo.
            form.ClientSize = new Size(960, 1000);
            form.PerformLayout();
            Invoke(form, "ShowPage", 1);
            form.PerformLayout();
            pages[1].Relayout();
            var actionBanner = Field<StatusBanner>(form, "_configActionBanner");
            Assert.Equal(0, pages[1].ScrollOffset);
            Assert.True(actionBanner.Top + pages[1].Content.Top >= 0);
            Assert.True(actionBanner.Bottom + pages[1].Content.Top <= pages[1].ClientSize.Height, "banner azione non visibile subito nella pagina Configurazione");
            Assert.Equal(BadgeKind.Required, actionBanner.BadgeStyle);
            Assert.Equal(WizardStrings.BadgeRequired, actionBanner.BadgeText);
        });
    }

    [Fact]
    public void WizardForm_PawnIoScelta_MostraSoloPannelloSelezionato()
    {
        var root = FindRepositoryRoot();
        Assert.NotNull(root);
        RunOnSta(() =>
        {
            using var form = new WizardForm(root!);
            form.CreateControl();
            form.PerformLayout();
            Invoke(form, "ShowPage", 2);
            form.PerformLayout();
            var installRadio = Field<RadioButton>(form, "_pawnIoInstallRadio");
            var skippedRadio = Field<RadioButton>(form, "_pawnIoSkippedRadio");
            var installPanel = Field<Panel>(form, "_pawnIoInstallPanel");
            var skippedPanel = Field<Panel>(form, "_pawnIoSkippedPanel");
            Assert.False(installRadio.Checked);
            Assert.True(skippedRadio.Checked);
            Assert.False(LogicalVisible(installPanel), "pannello installazione nascosto se non selezionato");
            Assert.True(LogicalVisible(skippedPanel));
            Assert.True(Field<WizardButton>(form, "_downloadPawnIoButton").Enabled == false);

            installRadio.Checked = true;
            form.PerformLayout();
            Field<WizardPage[]>(form, "_pages")[2].Relayout();
            Assert.True(LogicalVisible(installPanel));
            Assert.False(LogicalVisible(skippedPanel));
            Assert.False(skippedRadio.Checked);
            Assert.True(Field<WizardButton>(form, "_downloadPawnIoButton").Enabled);
            Assert.True(Field<WizardCard>(form, "_pawnIoInstallCard").BorderColor == WizardTheme.Accent);
            Assert.True(installPanel.Bottom <= Field<WizardCard>(form, "_pawnIoInstallCard").ClientSize.Height + 2);
            AssertNoTextClipping(Field<WizardPage[]>(form, "_pages")[2].Content, "PawnIO install selezionato");
        });
    }

    [Fact]
    public void WizardForm_SezioniLog_Esbandono_Contraggono_SenzaOverflow()
    {
        var root = FindRepositoryRoot();
        Assert.NotNull(root);
        RunOnSta(() =>
        {
            using var form = new WizardForm(root!);
            form.CreateControl();
            form.PerformLayout();
            var pages = Field<WizardPage[]>(form, "_pages");
            foreach (var (pageIndex, sectionField, boxField) in new[]
                     {
                         (0, "_prereqLogSection", "_prereqBox"),
                         (3, "_installLogSection", "_installLogBox"),
                         (7, "_maintLogSection", "_maintLogBox"),
                     })
            {
                Invoke(form, "ShowPage", pageIndex);
                form.PerformLayout();
                var page = pages[pageIndex];
                var section = Field<CollapsibleSection>(form, sectionField);
                var box = Field<TextBox>(form, boxField);
                page.Relayout();
                var collapsedContent = page.Content.Height;
                var collapsedSection = section.Height;
                Assert.False(section.Expanded);
                Assert.False(LogicalVisible(section.BodyFrame));

                section.Expanded = true;
                page.Relayout();
                form.PerformLayout();
                page.Relayout();
                Assert.True(section.Expanded);
                Assert.True(LogicalVisible(section.BodyFrame));
                Assert.True(section.Height > collapsedSection, $"sezione {sectionField} non espansa");
                Assert.True(page.Content.Height > collapsedContent, $"pagina {pageIndex} non cresciuta con log espanso");
                Assert.True(box.Visible || LogicalVisible(box));
                AssertTreeWithinParent(section, $"sezione {sectionField} espansa");
                AssertNoTextClipping(page.Content, $"pagina {pageIndex} log espanso");

                section.Expanded = false;
                page.Relayout();
                form.PerformLayout();
                page.Relayout();
                Assert.Equal(collapsedSection, section.Height);
                Assert.Equal(collapsedContent, page.Content.Height);
            }
        });
    }

    [Fact]
    public void WizardForm_StatoServizioPill_Aggiorna()
    {
        var root = FindRepositoryRoot();
        Assert.NotNull(root);
        RunOnSta(() =>
        {
            using var form = new WizardForm(root!);
            form.CreateControl();
            form.PerformLayout();
            var inspection = Field<PackageInspection>(form, "_inspection");
            var pill = Field<ServiceStatusPill>(form, "_servicePill");

            SetField(form, "_inspection", inspection with { HostInstalled = true, ServiceState = "Running" });
            Invoke(form, "UpdateServicePill");
            Assert.Equal(ServicePillState.Running, pill.State);
            Assert.Equal(WizardStrings.ServiceLabelRunning, pill.StatusText);

            SetField(form, "_inspection", inspection with { HostInstalled = true, ServiceState = "Stopped" });
            Invoke(form, "UpdateServicePill");
            Assert.Equal(ServicePillState.Stopped, pill.State);
            Assert.Equal(WizardStrings.ServiceLabelStopped, pill.StatusText);

            SetField(form, "_inspection", inspection with { HostInstalled = false, ServiceState = null });
            SetField(form, "_metadata", null);
            Invoke(form, "UpdateServicePill");
            Assert.Equal(ServicePillState.NotInstalled, pill.State);
            Assert.Equal(WizardStrings.ServiceLabelNotInstalled, pill.StatusText);

            var demoMetadata = new InstallMetadata("192.168.1.50", 8765, "192.168.1.20", "pi", new string('a', 64), "2027-12-31T00:00:00Z");
            SetField(form, "_metadata", demoMetadata);
            SetField(form, "_inspection", inspection with { HostInstalled = true, ServiceState = null });
            Invoke(form, "UpdateServicePill");
            Assert.Equal(ServicePillState.Unknown, pill.State);
            Assert.Equal(WizardStrings.ServiceLabelUnavailable, pill.StatusText);
            Assert.True(pill.MeasureWidth() > 0);
        });
    }

    [Fact]
    public void WizardForm_ScorrimentoPersonalizzato_SenzaSpaziVuoti()
    {
        var root = FindRepositoryRoot();
        Assert.NotNull(root);
        RunOnSta(() =>
        {
            using var form = new WizardForm(root!);
            form.ShowInTaskbar = false;
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(10, 10);
            form.CreateControl();
            form.Show();
            Application.DoEvents();
            form.ClientSize = new Size(900, 480);
            form.PerformLayout();
            Invoke(form, "ShowPage", 0);
            Application.DoEvents();
            form.PerformLayout();
            var page = Field<WizardPage[]>(form, "_pages")[0];
            page.Relayout();
            Assert.True(page.HasVerticalScroll);
            Assert.Equal(0, page.ScrollOffset);
            Assert.Equal(16, page.Content.Top);

            var viewport = page.ClientSize.Height;
            var maxOffset = page.Content.Height + 16 + 24 - viewport;
            page.ScrollTo(int.MaxValue);
            Assert.Equal(maxOffset, page.ScrollOffset);
            Assert.Equal(viewport - 24, page.Content.Bottom); // padding inferiore esatto, nessuno spazio vuoto anomalo

            // Rotella giù e su: torna esattamente in cima senza offset negativi o spazi vuoti.
            var wheel = typeof(WizardPage).GetMethod("OnMouseWheel", BindingFlags.Instance | BindingFlags.NonPublic)!;
            page.ScrollToTop();
            wheel.Invoke(page, new object[] { new MouseEventArgs(MouseButtons.None, 0, 10, 10, -120) });
            Assert.True(page.ScrollOffset > 0);
            wheel.Invoke(page, new object[] { new MouseEventArgs(MouseButtons.None, 0, 10, 10, 120) });
            Assert.Equal(0, page.ScrollOffset);
            Assert.Equal(16, page.Content.Top);

            // Ridimensionando la finestra mentre si è scorsi, il contenuto resta largo quanto la pagina e ancorato in alto.
            page.ScrollTo(int.MaxValue);
            form.ClientSize = new Size(1400, 480);
            form.PerformLayout();
            page.Relayout();
            Assert.Equal(16 - page.ScrollOffset, page.Content.Top);
            Assert.True(page.Content.Left >= 0 && page.Content.Right <= page.ClientSize.Width + 2);
            page.ScrollToTop();
            Assert.Equal(0, page.ScrollOffset);
            Assert.Equal(16, page.Content.Top);
            form.Hide();
        });
    }

    [Fact]
    public void WizardForm_MezzoSchermoERidimensionamento_Responsive()
    {
        var root = FindRepositoryRoot();
        Assert.NotNull(root);
        RunOnSta(() =>
        {
            using var form = new WizardForm(root!);
            form.CreateControl();
            form.PerformLayout();
            var pages = Field<WizardPage[]>(form, "_pages");
            foreach (var size in new[] { new Size(960, 1000), new Size(760, 480) })
            {
                form.ClientSize = size;
                form.PerformLayout();
                for (var i = 0; i < pages.Length; i++)
                {
                    Invoke(form, "ShowPage", i);
                    form.PerformLayout();
                    var page = pages[i];
                    page.Relayout();
                    Assert.Equal(0, page.ScrollOffset);
                    Assert.True(page.Content.Width <= page.ClientSize.Width + 2);
                    Assert.True(page.Content.Left >= 0 && page.Content.Right <= page.ClientSize.Width + 2);
                    AssertTreeWithinParent(page.Content, $"pagina {i} @{size.Width}x{size.Height}");
                    AssertNoTextClipping(page.Content, $"pagina {i} @{size.Width}x{size.Height}");
                    ForcePaint(page);
                }
            }

            // Intestazioni delle sezioni richiudibili leggibili anche a finestra stretta.
            foreach (var (sectionName, toggleField) in new[]
                     {
                         ("_prereqLogSection", "_prereqLogSection"),
                         ("_installLogSection", "_installLogSection"),
                         ("_maintLogSection", "_maintLogSection"),
                         ("_fingerprintLegacySection", "_fingerprintLegacySection"),
                         ("_stepsSummarySection", "_stepsSummarySection"),
                     })
            {
                var section = Field<CollapsibleSection>(form, toggleField);
                var toggle = section.ToggleButton;
                Assert.True(toggle.Width + 2 >= toggle.MeasureContentWidth(),
                    $"{sectionName}: testo del pulsante di apertura tagliato (needed={toggle.MeasureContentWidth()}, width={toggle.Width})");
            }
            var maintToggle = Field<CollapsibleSection>(form, "_maintLogSection").ToggleButton;
            Assert.Contains("Dettagli tecnici e log sanificato", maintToggle.Text, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void WizardForm_Badge_Colorati_Importanza()
    {
        var root = FindRepositoryRoot();
        Assert.NotNull(root);
        RunOnSta(() =>
        {
            using var form = new WizardForm(root!);
            form.CreateControl();
            form.PerformLayout();
            var expected = new (string Field, BadgeKind Kind, string Text)[]
            {
                ("_welcomeActionBanner", BadgeKind.Required, WizardStrings.BadgeRequired),
                ("_configActionBanner", BadgeKind.Required, WizardStrings.BadgeRequired),
                ("_pawnIoActionBanner", BadgeKind.Choice, WizardStrings.BadgeChoice),
                ("_installActionBanner", BadgeKind.Required, WizardStrings.BadgeRequired),
                ("_fingerprintActionBanner", BadgeKind.Action, WizardStrings.BadgeAction),
                ("_nextActionBanner", BadgeKind.Action, WizardStrings.BadgeAction),
                ("_stepsActionBanner", BadgeKind.Action, WizardStrings.BadgeAction),
                ("_maintActionBanner", BadgeKind.Optional, WizardStrings.BadgeOptional),
            };
            var colors = new HashSet<Color>();
            foreach (var (field, kind, text) in expected)
            {
                var banner = Field<StatusBanner>(form, field);
                Assert.Equal(kind, banner.BadgeStyle);
                Assert.Equal(text, banner.BadgeText);
                Assert.Contains(text, banner.AccessibleName ?? string.Empty, StringComparison.Ordinal);
                colors.Add(WizardTheme.BannerColors(kind).Back);
                ForcePaint(banner);
            }
            Assert.Equal(4, colors.Count); // Required, Choice, Action, Optional distinti
            var pages = Field<WizardPage[]>(form, "_pages");
            for (var i = 0; i < pages.Length; i++)
            {
                Invoke(form, "ShowPage", i);
                form.PerformLayout();
                pages[i].Relayout();
                AssertNoTextClipping(pages[i].Content, $"badge pagina {i}");
            }
        });
    }

    [Fact]
    public void WizardForm_PawnIoDeviceNotice_Evidente()
    {
        var root = FindRepositoryRoot();
        Assert.NotNull(root);
        RunOnSta(() =>
        {
            using var form = new WizardForm(root!);
            form.CreateControl();
            form.PerformLayout();
            Invoke(form, "ShowPage", 2);
            form.PerformLayout();
            Invoke(form, "SetPawnIoDeviceNotice", true);
            Field<WizardPage[]>(form, "_pages")[2].Relayout();
            form.PerformLayout();
            var banner = Field<StatusBanner>(form, "_pawnIoDeviceNoticeBanner");
            Assert.True(banner.HasContent);
            Assert.Equal(BannerKind.Success, banner.Kind);
            Assert.Equal(WizardStrings.PawnIoDeviceNoticeTitle, banner.Headline);
            Assert.Equal(WizardStrings.PawnIoDeviceNoticeBody, banner.Body);
            var card = Field<WizardCard>(form, "_pawnIoDeviceCard");
            Assert.Equal(WizardTheme.SuccessBack, card.BackColor);
            Assert.Equal(WizardTheme.SuccessBorder, card.BorderColor);
            Assert.Equal(WizardTheme.SuccessText, Field<Label>(form, "_pawnIoDeviceStatusLabel").ForeColor);
            var panel = Field<Panel>(form, "_pawnIoSkippedPanel");
            Assert.True(banner.Bottom <= panel.ClientSize.Height + 2, "avviso device PawnIO dentro il pannello");
            Assert.True(banner.Height >= banner.MeasureHeight(banner.Width) - 2);
            AssertNoTextClipping(Field<WizardPage[]>(form, "_pages")[2].Content, "PawnIO device notice");

            Invoke(form, "SetPawnIoDeviceNotice", false);
            Field<WizardPage[]>(form, "_pages")[2].Relayout();
            Assert.False(banner.HasContent);
            Assert.Equal(WizardTheme.Surface, card.BackColor);
            Assert.Equal(WizardTheme.CardBorder, card.BorderColor);
        });
    }

    [Fact]
    public void WizardForm_Impronta_GuidaChiara_CosaPercheCome()
    {
        var root = FindRepositoryRoot();
        Assert.NotNull(root);
        RunOnSta(() =>
        {
            using var form = new WizardForm(root!);
            form.CreateControl();
            form.PerformLayout();
            var fingerprint = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
            SetField(form, "_metadata", new InstallMetadata("192.168.1.50", 8765, "192.168.1.20", "pi", fingerprint, "2027-12-31T00:00:00Z"));
            Invoke(form, "ShowPage", 4);
            form.PerformLayout();
            var pages = Field<WizardPage[]>(form, "_pages");
            pages[4].Relayout();

            Assert.Equal(WizardStrings.FingerprintWhyTitle, Field<Label>(form, "_fingerprintWhyTitleLabel").Text);
            Assert.Equal(WizardStrings.FingerprintWhyText, Field<Label>(form, "_fingerprintInfoLabel").Text);
            Assert.Equal(WizardStrings.FingerprintCardTitle, Field<Label>(form, "_fingerprintTitleLabel").Text);
            Assert.Equal(WizardStrings.FingerprintCardSubtitle, Field<Label>(form, "_fingerprintSubtitleLabel").Text);
            Assert.Equal(fingerprint, Field<TextBox>(form, "_fingerprintBox").Text);
            Assert.True(Field<WizardButton>(form, "_copyFingerprintButton").Enabled);
            var validity = Field<Label>(form, "_fingerprintValidityLabel");
            Assert.Contains("2027-12-31T00:00:00Z", validity.Text, StringComparison.Ordinal);
            var step1 = Field<ChecklistRow>(form, "_fingerprintStep1Row");
            var step2 = Field<ChecklistRow>(form, "_fingerprintStep2Row");
            var step3 = Field<ChecklistRow>(form, "_fingerprintStep3Row");
            Assert.Equal(WizardStrings.FingerprintStep1Title, step1.TitleText);
            Assert.Equal(WizardStrings.FingerprintStep2Title, step2.TitleText);
            Assert.Contains("http://192.168.1.20:8090", step2.DetailText, StringComparison.Ordinal);
            Assert.Equal(WizardStrings.FingerprintStep3Title, step3.TitleText);
            Assert.Contains("https://192.168.1.50:8765", step3.DetailText, StringComparison.Ordinal);
            Assert.Contains("Certificate fingerprint (SHA-256)", step3.DetailText, StringComparison.Ordinal);
            Assert.False(Field<CollapsibleSection>(form, "_fingerprintLegacySection").Expanded);
            Assert.Contains("pfmonitor-host-ca.crt", Field<TextBox>(form, "_fingerprintLegacyBox").Text, StringComparison.Ordinal);
            AssertNoTextClipping(pages[4].Content, "pagina impronta");

            // Senza metadati: messaggio chiaro e passi con segnaposto.
            SetField(form, "_metadata", null);
            Invoke(form, "ShowPage", 4);
            form.PerformLayout();
            pages[4].Relayout();
            Assert.Equal(WizardStrings.FingerprintNoMetadata, Field<Label>(form, "_fingerprintValidityLabel").Text);
            Assert.Contains("<IP_PI>", Field<ChecklistRow>(form, "_fingerprintStep2Row").DetailText, StringComparison.Ordinal);
            Assert.False(Field<WizardButton>(form, "_copyFingerprintButton").Enabled);
        });
    }

    [Fact]
    public void WizardForm_PassiHomeCanvas_ChecklistCliccabile_Importanza()
    {
        var root = FindRepositoryRoot();
        Assert.NotNull(root);
        RunOnSta(() =>
        {
            using var form = new WizardForm(root!);
            form.CreateControl();
            form.PerformLayout();
            var fingerprint = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
            SetField(form, "_metadata", new InstallMetadata("192.168.1.50", 8765, "192.168.1.20", "pi", fingerprint, "2027-12-31T00:00:00Z"));
            const string demoToken = "DEMO-ONLY-NOT-A-REAL-TOKEN-0123456789";
            Field<TokenVault>(form, "_tokenVault").Set(demoToken);
            var pages = Field<WizardPage[]>(form, "_pages");
            Assert.Equal(8, pages.Length);
            Invoke(form, "ShowPage", 6);
            form.PerformLayout();
            pages[6].Relayout();

            var items = Field<WizardStepItem[]>(form, "_stepItems");
            Assert.Equal(7, items.Length);
            Assert.Equal(3, items.Count(item => item.Importance == StepImportance.Required));
            Assert.Equal(2, items.Count(item => item.Importance == StepImportance.Recommended));
            Assert.Equal(2, items.Count(item => item.Importance == StepImportance.Optional));
            Assert.All(items, item => Assert.False(item.Checked));
            Assert.Contains(WizardStrings.BadgeRequired, items[0].AccessibleName ?? string.Empty, StringComparison.Ordinal);
            Assert.Contains(WizardStrings.StepDartTitle, items[0].TitleText, StringComparison.Ordinal);
            Assert.Contains("http://192.168.1.20:8090", items[1].DetailText, StringComparison.Ordinal);
            Assert.Contains("https://192.168.1.50:8765", items[3].DetailText, StringComparison.Ordinal);
            Assert.Equal(WizardStrings.StepsProgress(0, 7), Field<Label>(form, "_stepsProgressLabel").Text);

            // Click sulla casella: stato e contatore aggiornati.
            var onClick = typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!;
            onClick.Invoke(items[0], new object[] { EventArgs.Empty });
            Assert.True(items[0].Checked);
            Assert.Equal(WizardStrings.StepsProgress(1, 7), Field<Label>(form, "_stepsProgressLabel").Text);
            onClick.Invoke(items[6], new object[] { EventArgs.Empty });
            Assert.Equal(WizardStrings.StepsProgress(2, 7), Field<Label>(form, "_stepsProgressLabel").Text);
            pages[6].Relayout();
            form.PerformLayout();
            AssertNoTextClipping(pages[6].Content, "pagina passi");

            // Riepilogo senza token, richiudibile di default.
            var summaryBox = Field<TextBox>(form, "_nextStepsBox");
            Assert.DoesNotContain(demoToken, summaryBox.Text, StringComparison.Ordinal);
            Assert.Contains("https://192.168.1.50:8765", summaryBox.Text, StringComparison.Ordinal);
            var section = Field<CollapsibleSection>(form, "_stepsSummarySection");
            Assert.False(section.Expanded);
            var collapsedHeight = pages[6].Content.Height;
            section.Expanded = true;
            pages[6].Relayout();
            form.PerformLayout();
            pages[6].Relayout();
            Assert.True(pages[6].Content.Height > collapsedHeight);
            Assert.True(Field<WizardButton>(form, "_copySummaryButton").Enabled);
            Assert.True(Field<WizardButton>(form, "_openPanelButtonSteps").Enabled);
            Assert.Equal(WizardStrings.NextMaintenance, Field<WizardButton>(form, "_nextButton").Text);
            ForcePaint(items[0]);
            ForcePaint(items[5]);
        });
    }

    [Fact]
    public void ScreenshotEvidence_Sanitizzati_SeRichiesto()
    {
        var outputDir = Environment.GetEnvironmentVariable("PFMONITOR_WIZARD_SCREENSHOT_DIR");
        if (string.IsNullOrWhiteSpace(outputDir))
            return;
        var root = FindRepositoryRoot();
        Assert.NotNull(root);
        Directory.CreateDirectory(outputDir);
        var demoSnapshot = new NetworkSnapshot(new[]
        {
            new NetworkAddressInfo("192.168.1.50", 12, "Ethernet demo", "Private", true),
        });
        var demoFingerprint = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
        var demoMetadata = new InstallMetadata("192.168.1.50", 8765, "192.168.1.20", "pi", demoFingerprint, "2027-12-31T00:00:00Z");
        var demoToken = "DEMO-ONLY-NOT-A-REAL-TOKEN-0123456789";

        void ApplyDemoConfig(WizardForm form)
        {
            SetField(form, "_networkSnapshot", demoSnapshot);
            Field<TextBox>(form, "_panelIpBox").Text = "192.168.1.20";
            var listen = Field<ComboBox>(form, "_listenCombo");
            listen.Items.Clear();
            listen.Items.Add("192.168.1.50");
            listen.Text = "192.168.1.50";
            Field<TextBox>(form, "_panelUserBox").Text = "pi";
            Field<NumericUpDown>(form, "_portNumeric").Value = 8765;
            Field<WizardCheckBox>(form, "_generateTokenCheck").Checked = true;
            Invoke(form, "UpdateTokenChoiceHint");
            Invoke(form, "EvaluateConfig", false);
        }

        void ApplyDemoState(WizardForm form)
        {
            SetField(form, "_metadata", demoMetadata);
            SetField(form, "_installedInput", demoMetadata.ToWizardInput());
            Field<TokenVault>(form, "_tokenVault").Set(demoToken);
            SetField(form, "_inspection", Field<PackageInspection>(form, "_inspection") with { HostInstalled = true, ServiceState = "Running" });
            ApplyDemoConfig(form);
            Invoke(form, "UpdatePrereqText");
            Invoke(form, "RefreshInstallPage");
            Invoke(form, "RefreshFingerprintPage");
            Invoke(form, "RefreshNextStepsPage");
            Invoke(form, "RefreshMaintenancePage");
            Invoke(form, "UpdateServicePill");
        }

        void Capture(Control control, string fileName)
        {
            using var bitmap = new Bitmap(control.Width, control.Height);
            control.DrawToBitmap(bitmap, new Rectangle(0, 0, control.Width, control.Height));
            bitmap.Save(Path.Combine(outputDir, fileName), ImageFormat.Png);
            Assert.True(new FileInfo(Path.Combine(outputDir, fileName)).Length > 1000, $"screenshot vuoto: {fileName}");
        }

        RunOnSta(() =>
        {
            using (var form = new WizardForm(root!))
            {
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(30, 30);
                form.ShowInTaskbar = false;
                form.CreateControl();
                form.Show();
                form.Activate();
                Application.DoEvents();
                ApplyDemoState(form);
                var pages = Field<WizardPage[]>(form, "_pages");
                var names = new[]
                {
                    "01-prerequisiti.png",
                    "02-configurazione.png",
                    "03-scelta-pawnio.png",
                    "04-installazione.png",
                    "05-impronta.png",
                    "06-homecanvas.png",
                    "07-passi-homecanvas.png",
                    "08-manutenzione.png",
                };
                for (var i = 0; i < pages.Length; i++)
                {
                    Invoke(form, "ShowPage", i);
                    if (i == 1)
                    {
                        // ShowPage rilegge la rete reale: per lo screenshot dimostrativo usare solo dati di esempio.
                        ApplyDemoConfig(form);
                        Invoke(form, "RelayoutPage", 1);
                    }
                    else if (i == 7)
                    {
                        // ShowPage rilegge lo stato reale del PC: mantenere lo stato dimostrativo sanificato.
                        SetField(form, "_metadata", demoMetadata);
                        SetField(form, "_installedInput", demoMetadata.ToWizardInput());
                        SetField(form, "_inspection", Field<PackageInspection>(form, "_inspection") with { HostInstalled = true, ServiceState = "Running" });
                        Field<TokenVault>(form, "_tokenVault").Set(demoToken);
                        Invoke(form, "RefreshMaintenancePage");
                        Invoke(form, "UpdateServicePill");
                    }
                    Application.DoEvents();
                    form.PerformLayout();
                    pages[i].Relayout();
                    Application.DoEvents();
                    Capture(form, names[i]);
                }
                form.Hide();
            }

            // Dialogo di conferma coerente (esempio sanificato).
            using (var dialog = new WizardDialog(
                       WizardStrings.PawnIoInstallConfirmTitle,
                       WizardStrings.PawnIoInstallConfirmHeadline,
                       WizardStrings.PawnIoInstallConfirmMessage(
                           @"C:\Users\demo\Downloads\PawnIO_setup.exe",
                           PawnIoPolicy.ExpectedSha256,
                           PawnIoPolicy.ExpectedFileVersion,
                           "Valid",
                           "CN=namazso.eu, O=namazso"),
                       WizardStrings.PawnIoInstallConfirmDetails(
                           @"C:\Users\demo\Downloads\PawnIO_setup.exe",
                           PawnIoPolicy.ExpectedSha256,
                           PawnIoPolicy.ExpectedFileVersion,
                           "Valid",
                           "CN=namazso.eu, O=namazso"),
                       WizardStrings.PawnIoInstallConfirmLabel,
                       WizardStrings.DialogCancel,
                       confirmMode: true,
                       WizardDialogKind.Info,
                       destructive: false))
            {
                dialog.StartPosition = FormStartPosition.Manual;
                dialog.Location = new Point(80, 80);
                dialog.ShowInTaskbar = false;
                dialog.CreateControl();
                dialog.Show();
                Application.DoEvents();
                Capture(dialog, "dialog-conferma-pawnio.png");
                dialog.Hide();
            }

            // 200% DPI su finestra minima scalata (1520x1000): stessa pagina con dati dimostrativi.
            using (var scaledForm = new WizardForm(root!))
            {
                scaledForm.StartPosition = FormStartPosition.Manual;
                scaledForm.Location = new Point(20, 20);
                scaledForm.ShowInTaskbar = false;
                scaledForm.CreateControl();
                scaledForm.Show();
                scaledForm.Activate();
                Application.DoEvents();
                ApplyDemoState(scaledForm);
                scaledForm.SetTestScale(2f);
                scaledForm.ClientSize = new Size(1520, 1000);
                scaledForm.PerformLayout();
                Invoke(scaledForm, "ShowPage", 2);
                Application.DoEvents();
                scaledForm.PerformLayout();
                Field<WizardPage[]>(scaledForm, "_pages")[2].Relayout();
                Application.DoEvents();
                Capture(scaledForm, "09-scalatura-200-pawnio.png");
                scaledForm.Hide();
            }

            // Mezzo schermo (960x1000): pagine più dense, per verificare il responsive design.
            using (var halfForm = new WizardForm(root!))
            {
                halfForm.StartPosition = FormStartPosition.Manual;
                halfForm.Location = new Point(20, 20);
                halfForm.ShowInTaskbar = false;
                halfForm.CreateControl();
                halfForm.Show();
                halfForm.Activate();
                Application.DoEvents();
                ApplyDemoState(halfForm);
                halfForm.ClientSize = new Size(960, 1000);
                halfForm.PerformLayout();
                var halfPages = Field<WizardPage[]>(halfForm, "_pages");
                foreach (var (pageIndex, fileName) in new[]
                         {
                             (0, "10-mezzo-schermo-prerequisiti.png"),
                             (1, "11-mezzo-schermo-configurazione.png"),
                             (3, "12-mezzo-schermo-installazione.png"),
                             (4, "13-mezzo-schermo-impronta.png"),
                             (6, "14-mezzo-schermo-passi.png"),
                             (7, "15-mezzo-schermo-manutenzione.png"),
                         })
                {
                    Invoke(halfForm, "ShowPage", pageIndex);
                    if (pageIndex == 1)
                    {
                        ApplyDemoConfig(halfForm);
                        Invoke(halfForm, "RelayoutPage", 1);
                    }
                    else if (pageIndex == 7)
                    {
                        SetField(halfForm, "_metadata", demoMetadata);
                        SetField(halfForm, "_installedInput", demoMetadata.ToWizardInput());
                        SetField(halfForm, "_inspection", Field<PackageInspection>(halfForm, "_inspection") with { HostInstalled = true, ServiceState = "Running" });
                        Field<TokenVault>(halfForm, "_tokenVault").Set(demoToken);
                        Invoke(halfForm, "RefreshMaintenancePage");
                        Invoke(halfForm, "UpdateServicePill");
                    }
                    Application.DoEvents();
                    halfForm.PerformLayout();
                    halfPages[pageIndex].Relayout();
                    Application.DoEvents();
                    Capture(halfForm, fileName);
                }
                halfForm.Hide();
            }
        });
    }
}
