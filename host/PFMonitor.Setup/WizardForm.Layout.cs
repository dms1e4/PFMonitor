using System.Drawing;
using System.Windows.Forms;

namespace PFMonitor.Setup;

internal sealed partial class WizardForm
{
    private const TextFormatFlags WrapFlags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
    private const TextFormatFlags SingleFlags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;

    private int WrappedHeight(string text, Font font, int width)
    {
        if (string.IsNullOrEmpty(text))
            return 0;
        return TextRenderer.MeasureText(text, font, new Size(Math.Max(1, width), int.MaxValue), WrapFlags).Height;
    }

    private int SingleLineHeight(Font font)
        => TextRenderer.MeasureText("Ag", font, new Size(int.MaxValue, int.MaxValue), SingleFlags).Height;

    private int TextWidth(string text, Font font)
        => string.IsNullOrEmpty(text) ? 0 : TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue), SingleFlags).Width;

    private int PlaceWrapped(Label label, int x, int y, int width)
    {
        if (string.IsNullOrEmpty(label.Text))
        {
            label.Visible = false;
            label.Bounds = new Rectangle(x, y, width, 0);
            return 0;
        }
        label.Visible = true;
        var height = WrappedHeight(label.Text, label.Font, width) + 2;
        label.Bounds = new Rectangle(x, y, width, height);
        return height;
    }

    private int PlaceSingle(Label label, int x, int y, int width)
    {
        if (string.IsNullOrEmpty(label.Text))
        {
            label.Visible = false;
            label.Bounds = new Rectangle(x, y, width, 0);
            return 0;
        }
        label.Visible = true;
        var height = SingleLineHeight(label.Font) + 2;
        label.Bounds = new Rectangle(x, y, width, height);
        return height;
    }

    private void PlaceButton(WizardButton button, int x, int y, int? width = null, int? height = null)
    {
        var buttonHeight = height ?? S(38);
        var buttonWidth = width ?? Math.Max(S(120), button.MeasureContentWidth());
        buttonWidth = Math.Max(S(60), buttonWidth);
        button.Bounds = new Rectangle(x, y, buttonWidth, buttonHeight);
    }

    private int LayoutFieldBlock(int x, int y, int width, Label label, Control input, Label hint, int fieldHeight = 38)
    {
        y += PlaceSingle(label, x, y, width);
        y += S(4);
        input.Bounds = new Rectangle(x, y, Math.Max(S(80), width), S(fieldHeight));
        y += S(fieldHeight) + S(5);
        y += PlaceWrapped(hint, x, y, width);
        return y;
    }

    private int LayoutChecklistRow(ChecklistRow row, int x, int y, int width, int gapAfter = 4)
    {
        if (string.IsNullOrEmpty(row.TitleText) && string.IsNullOrEmpty(row.DetailText))
        {
            row.Visible = false;
            row.Bounds = new Rectangle(x, y, width, 0);
            return y;
        }
        row.Visible = true;
        var height = row.MeasureHeight(width);
        row.Bounds = new Rectangle(x, y, width, height);
        return y + height + gapAfter;
    }

    private int LayoutCopyRow(Label label, FieldFrame frame, WizardButton button, int x, int y, int width, int fieldHeight = 38)
    {
        y += PlaceSingle(label, x, y, width);
        y += S(4);
        var buttonWidth = Math.Max(S(120), button.MeasureContentWidth());
        var fieldHeightPx = S(fieldHeight);
        var frameWidth = width - buttonWidth - S(10);
        if (frameWidth >= S(180))
        {
            frame.Bounds = new Rectangle(x, y, frameWidth, fieldHeightPx);
            PlaceButton(button, x + frameWidth + S(10), y, buttonWidth, fieldHeightPx);
            y += fieldHeightPx;
        }
        else
        {
            frame.Bounds = new Rectangle(x, y, Math.Max(S(120), width), fieldHeightPx);
            y += fieldHeightPx + S(6);
            PlaceButton(button, x, y, Math.Min(width, buttonWidth), fieldHeightPx);
            y += fieldHeightPx;
        }
        return y;
    }

    private int LayoutFlowButtons(Control parent, int x, int y, int width, int buttonHeight, params WizardButton[] buttons)
    {
        var gapX = S(10);
        var gapY = S(10);
        var cursorX = x;
        var rowY = y;
        foreach (var button in buttons)
        {
            var buttonWidth = Math.Min(width, Math.Max(S(120), button.MeasureContentWidth()));
            if (cursorX > x && cursorX + buttonWidth > x + width)
            {
                cursorX = x;
                rowY += buttonHeight + gapY;
            }
            button.Bounds = new Rectangle(cursorX, rowY, buttonWidth, buttonHeight);
            cursorX += buttonWidth + gapX;
        }
        return rowY + buttonHeight;
    }

    private int LayoutWelcomePage(int width)
    {
        var pad = S(18);
        var gap = S(14);
        var y = 0;

        y += PlaceWrapped(_welcomeIntroLabel, 0, y, width) + gap;

        var actionHeight = _welcomeActionBanner.MeasureHeight(width);
        _welcomeActionBanner.Bounds = new Rectangle(0, y, width, actionHeight);
        y += actionHeight + gap;

        // Card stato prerequisiti.
        {
            var inner = width - pad * 2;
            var cy = pad;
            cy += PlaceWrapped(_prereqChecklistTitleLabel, pad, cy, inner) + S(8);
            foreach (var row in new[]
                     {
                         _prereqPackageRow, _prereqHostRow, _prereqNetworkRow, _prereqPawnIoRow,
                         _prereqInstalledRow, _prereqOptionalRow,
                     })
            {
                if (row == _prereqOptionalRow && !_prereqOptionalVisible)
                    continue;
                var rowHeight = row.MeasureHeight(inner);
                row.Bounds = new Rectangle(pad, cy, inner, rowHeight);
                cy += rowHeight + S(2);
            }
            cy += S(8);
            var refreshWidth = Math.Max(S(160), _refreshPrereqButton.MeasureContentWidth());
            PlaceButton(_refreshPrereqButton, pad, cy, Math.Min(inner, refreshWidth), S(38));
            cy += S(38);
            var cardHeight = cy + pad;
            _prereqChecklistCard.Bounds = new Rectangle(0, y, width, cardHeight);
            y += cardHeight + gap;
        }

        _prereqLogSection.SetSurfaceBackColor(WizardTheme.WindowBack);
        var logHeight = _prereqLogSection.PreferredHeight;
        _prereqLogSection.Bounds = new Rectangle(0, y, width, logHeight);
        y += logHeight;
        return y;
    }

    private int LayoutConfigPage(int width)
    {
        var pad = S(18);
        var gap = S(14);
        var y = 0;
        var actionHeight = _configActionBanner.MeasureHeight(width);
        _configActionBanner.Bounds = new Rectangle(0, y, width, actionHeight);
        y += actionHeight + gap;

        // Card reti private in evidenza con check visivo dell'esito.
        {
            var inner = width - pad * 2;
            var cy = pad;
            cy += PlaceWrapped(_configNetworkTitleLabel, pad, cy, inner) + S(4);
            cy += PlaceWrapped(_configNetworkHelpLabel, pad, cy, inner) + S(8);
            cy += PlaceWrapped(_networkSummaryLabel, pad, cy, inner) + S(10);
            var checkHeight = _networkCheckRow.MeasureHeight(inner);
            _networkCheckRow.Bounds = new Rectangle(pad, cy, inner, checkHeight);
            cy += checkHeight + S(12);
            var buttonWidth = Math.Max(S(180), _checkConfigButton.MeasureContentWidth());
            PlaceButton(_checkConfigButton, pad, cy, Math.Min(inner, buttonWidth), S(40));
            cy += S(40);
            var cardHeight = cy + pad;
            _configNetworkCard.Bounds = new Rectangle(0, y, width, cardHeight);
            y += cardHeight + gap;
        }

        // Card parametri.
        {
            var inner = width - pad * 2;
            var cy = pad;
            var titleWidth = TextWidth(_configFormTitleLabel.Text, _configFormTitleLabel.Font) + 4;
            var badgeWidth = _configRequiredBadge.MeasureWidth();
            var badgeHeight = _configRequiredBadge.MeasureHeight();
            if (titleWidth + badgeWidth + S(16) <= inner)
            {
                var titleHeight = PlaceSingle(_configFormTitleLabel, pad, cy, titleWidth);
                _configRequiredBadge.Visible = true;
                _configRequiredBadge.Bounds = new Rectangle(pad + inner - badgeWidth, cy + Math.Max(0, (titleHeight - badgeHeight) / 2), badgeWidth, badgeHeight);
                cy += Math.Max(titleHeight, badgeHeight) + S(10);
            }
            else
            {
                cy += PlaceSingle(_configFormTitleLabel, pad, cy, inner) + S(4);
                _configRequiredBadge.Visible = true;
                _configRequiredBadge.Bounds = new Rectangle(pad, cy, badgeWidth, badgeHeight);
                cy += badgeHeight + S(8);
            }

            if (inner >= S(640))
            {
                var colGap = S(24);
                var colWidth = (inner - colGap) / 2;
                var row1Y = cy;
                var left1 = LayoutFieldBlock(pad, row1Y, colWidth, _panelIpLabel, _panelIpFrame, _panelIpHintLabel);
                var right1 = LayoutFieldBlock(pad + colWidth + colGap, row1Y, colWidth, _listenLabel, _listenFrame, _listenHintLabel);
                cy = Math.Max(left1, right1) + S(14);
                var row2Y = cy;
                var left2 = LayoutFieldBlock(pad, row2Y, colWidth, _panelUserLabel, _panelUserFrame, _panelUserHintLabel);
                var right2 = LayoutFieldBlock(pad + colWidth + colGap, row2Y, colWidth, _portLabel, _portFrame, _portHintLabel);
                cy = Math.Max(left2, right2);
            }
            else
            {
                cy = LayoutFieldBlock(pad, cy, inner, _panelIpLabel, _panelIpFrame, _panelIpHintLabel) + S(12);
                cy = LayoutFieldBlock(pad, cy, inner, _listenLabel, _listenFrame, _listenHintLabel) + S(12);
                cy = LayoutFieldBlock(pad, cy, inner, _panelUserLabel, _panelUserFrame, _panelUserHintLabel) + S(12);
                cy = LayoutFieldBlock(pad, cy, inner, _portLabel, _portFrame, _portHintLabel);
            }
            var cardHeight = cy + pad;
            _configFormCard.Bounds = new Rectangle(0, y, width, cardHeight);
            y += cardHeight + gap;
        }

        // Card token.
        {
            var inner = width - pad * 2;
            var cy = pad;
            cy += PlaceWrapped(_configTokenTitleLabel, pad, cy, inner) + S(8);
            var checkHeight = _generateTokenCheck.MeasureHeight(inner);
            _generateTokenCheck.Bounds = new Rectangle(pad, cy, inner, checkHeight);
            cy += checkHeight + S(2);
            cy += PlaceWrapped(_tokenChoiceHintLabel, pad, cy, inner);
            var cardHeight = cy + pad;
            _configTokenCard.Bounds = new Rectangle(0, y, width, cardHeight);
            y += cardHeight;
        }
        return y;
    }

    private int LayoutPawnIoPage(int width)
    {
        var pad = S(18);
        var gap = S(14);
        var y = 0;
        var actionHeight = _pawnIoActionBanner.MeasureHeight(width);
        _pawnIoActionBanner.Bounds = new Rectangle(0, y, width, actionHeight);
        y += actionHeight + gap;

        var installChosen = _pawnIoInstallRadio.Checked;
        var skippedChosen = _pawnIoSkippedRadio.Checked;

        // Card scelta Installa PawnIO.
        {
            var inner = width - pad * 2;
            var radioHeight = SingleLineHeight(_pawnIoInstallRadio.Font) + S(2);
            var subtitleX = pad + S(26);
            var subtitleWidth = Math.Max(S(120), inner - S(26));
            var subtitleTop = pad + radioHeight + S(2);
            var subtitleHeight = PlaceWrapped(_pawnIoInstallSubtitleLabel, subtitleX, subtitleTop, subtitleWidth);
            var panelTop = subtitleTop + subtitleHeight + S(12);

            var cy = 0;
            cy += PlaceWrapped(_pawnIoExplanationLabel, 0, cy, inner) + S(12);
            cy += PlaceSingle(_pawnIoReferencesTitleLabel, 0, cy, inner) + S(4);

            var repoSize = _pawnIoRepoLink.PreferredSize;
            var wikiSize = _pawnIoWikiLink.PreferredSize;
            if (repoSize.Width + wikiSize.Width + S(20) <= inner)
            {
                _pawnIoRepoLink.Location = new Point(0, cy);
                _pawnIoWikiLink.Location = new Point(repoSize.Width + S(20), cy);
                cy += Math.Max(repoSize.Height, wikiSize.Height);
            }
            else
            {
                _pawnIoRepoLink.Location = new Point(0, cy);
                cy += repoSize.Height + S(2);
                _pawnIoWikiLink.Location = new Point(0, cy);
                cy += wikiSize.Height + S(2);
            }
            cy += S(10);

            cy += PlaceSingle(_pawnIoVerifiedTitleLabel, 0, cy, inner) + S(4);
            cy += PlaceWrapped(_pawnIoDataLabel, 0, cy, inner) + S(12);

            // Download guidato + stato.
            var downloadWidth = Math.Min(inner, Math.Max(S(180), _downloadPawnIoButton.MeasureContentWidth()));
            var buttonHeight = S(38);
            _downloadPawnIoButton.Bounds = new Rectangle(0, cy, downloadWidth, buttonHeight);
            var remaining = inner - downloadWidth - S(14);
            if (remaining >= S(220))
            {
                var statusHeight = PlaceWrapped(_pawnIoDownloadStatusLabel, downloadWidth + S(14), cy + S(2), remaining);
                var rowHeight = Math.Max(buttonHeight, statusHeight == 0 ? 0 : statusHeight + S(2));
                cy += rowHeight + S(10);
            }
            else
            {
                cy += buttonHeight + S(6);
                cy += PlaceWrapped(_pawnIoDownloadStatusLabel, 0, cy, inner) + S(10);
            }

            cy += PlaceWrapped(_pawnIoManualLabel, 0, cy, inner) + S(6);

            var browseWidth = Math.Max(S(96), _browsePawnIoButton.MeasureContentWidth());
            var verifyWidth = Math.Max(S(120), _verifyPawnIoButton.MeasureContentWidth());
            var rowButtonHeight = S(36);
            if (inner - browseWidth - verifyWidth - S(16) >= S(200))
            {
                var frameWidth = inner - browseWidth - verifyWidth - S(16);
                _pawnIoPathFrame.Bounds = new Rectangle(0, cy, frameWidth, rowButtonHeight);
                PlaceButton(_browsePawnIoButton, frameWidth + S(8), cy, browseWidth, rowButtonHeight);
                PlaceButton(_verifyPawnIoButton, frameWidth + browseWidth + S(16), cy, verifyWidth, rowButtonHeight);
                cy += rowButtonHeight + S(8);
            }
            else
            {
                _pawnIoPathFrame.Bounds = new Rectangle(0, cy, inner, rowButtonHeight);
                cy += rowButtonHeight + S(6);
                PlaceButton(_browsePawnIoButton, 0, cy, Math.Min(inner, browseWidth), rowButtonHeight);
                PlaceButton(_verifyPawnIoButton, Math.Min(inner, browseWidth) + S(8), cy, Math.Min(inner - browseWidth - S(8), verifyWidth), rowButtonHeight);
                cy += rowButtonHeight + S(8);
            }

            cy += PlaceWrapped(_pawnIoVerifyLabel, 0, cy, inner) + S(10);

            var installWidth = Math.Min(inner, Math.Max(S(220), _installPawnIoButton.MeasureContentWidth()));
            var installHeight = S(38);
            _installPawnIoButton.Bounds = new Rectangle(0, cy, installWidth, installHeight);
            var remainingInstall = inner - installWidth - S(14);
            if (remainingInstall >= S(200))
            {
                var statusHeight = PlaceWrapped(_pawnIoInstallStatusLabel, installWidth + S(14), cy + S(2), remainingInstall);
                var rowHeight = Math.Max(installHeight, statusHeight == 0 ? 0 : statusHeight + S(2));
                cy += rowHeight;
            }
            else
            {
                cy += installHeight + S(6);
                cy += PlaceWrapped(_pawnIoInstallStatusLabel, 0, cy, inner);
            }

            _pawnIoInstallPanel.Bounds = new Rectangle(pad, panelTop, inner, cy);
            _pawnIoInstallPanel.Visible = installChosen;
            var cardHeight = installChosen ? panelTop + cy + pad : subtitleTop + subtitleHeight + pad;
            _pawnIoInstallCard.Bounds = new Rectangle(0, y, width, cardHeight);
            _pawnIoInstallRadio.Bounds = new Rectangle(pad, pad - S(2), inner, radioHeight);
            y += cardHeight + S(12);
        }

        // Card scelta Continua senza PawnIO.
        {
            var inner = width - pad * 2;
            var radioHeight = SingleLineHeight(_pawnIoSkippedRadio.Font) + S(2);
            var subtitleX = pad + S(26);
            var subtitleWidth = Math.Max(S(120), inner - S(26));
            var subtitleTop = pad + radioHeight + S(2);
            var subtitleHeight = PlaceWrapped(_pawnIoSkippedSubtitleLabel, subtitleX, subtitleTop, subtitleWidth);
            var panelTop = subtitleTop + subtitleHeight + S(12);

            var infoHeight = PlaceWrapped(_pawnIoSkippedInfoLabel, 0, 0, inner);
            var noticeHeight = _pawnIoDeviceNoticeBanner.MeasureHeight(inner);
            var panelHeight = infoHeight;
            if (noticeHeight > 0)
            {
                panelHeight += S(10) + noticeHeight;
                _pawnIoDeviceNoticeBanner.Bounds = new Rectangle(0, infoHeight + S(10), inner, noticeHeight);
            }
            else
            {
                _pawnIoDeviceNoticeBanner.Bounds = new Rectangle(0, infoHeight, inner, 0);
            }
            _pawnIoSkippedPanel.Bounds = new Rectangle(pad, panelTop, inner, panelHeight);
            _pawnIoSkippedPanel.Visible = skippedChosen;
            var cardHeight = skippedChosen ? panelTop + panelHeight + pad : subtitleTop + subtitleHeight + pad;
            _pawnIoSkippedCard.Bounds = new Rectangle(0, y, width, cardHeight);
            _pawnIoSkippedRadio.Bounds = new Rectangle(pad, pad - S(2), inner, radioHeight);
            y += cardHeight + S(12);
        }

        // Card stato device.
        {
            var inner = width - pad * 2;
            var cy = pad;
            cy += PlaceWrapped(_pawnIoDeviceTitleLabel, pad, cy, inner) + S(6);
            cy += PlaceWrapped(_pawnIoDeviceStatusLabel, pad, cy, inner);
            var cardHeight = cy + pad;
            _pawnIoDeviceCard.Bounds = new Rectangle(0, y, width, cardHeight);
            y += cardHeight;
        }

        return y;
    }

    private int LayoutInstallPage(int width)
    {
        var pad = S(18);
        var gap = S(14);
        var y = 0;
        var actionHeight = _installActionBanner.MeasureHeight(width);
        _installActionBanner.Bounds = new Rectangle(0, y, width, actionHeight);
        y += actionHeight + gap;

        // Riepilogo e azioni.
        {
            var inner = width - pad * 2;
            var cy = pad;
            cy += PlaceWrapped(_installSummaryTitleLabel, pad, cy, inner) + S(8);
            cy = LayoutChecklistRow(_installSummaryOperationRow, pad, cy, inner, S(4));
            cy = LayoutChecklistRow(_installSummaryTokenRow, pad, cy, inner, S(4));
            cy = LayoutChecklistRow(_installSummaryPawnIoRow, pad, cy, inner, S(4));
            cy = LayoutChecklistRow(_installSummaryChecksRow, pad, cy, inner, S(14));

            var installWidth = Math.Min(inner, Math.Max(S(180), _runInstallButton.MeasureContentWidth()));
            var verifyWidth = Math.Min(inner, Math.Max(S(170), _runVerifyButton.MeasureContentWidth()));
            var buttonHeight = S(40);
            if (installWidth + verifyWidth + S(10) <= inner)
            {
                PlaceButton(_runInstallButton, pad, cy, installWidth, buttonHeight);
                PlaceButton(_runVerifyButton, pad + installWidth + S(10), cy, verifyWidth, buttonHeight);
                cy += buttonHeight;
            }
            else
            {
                PlaceButton(_runInstallButton, pad, cy, installWidth, buttonHeight);
                cy += buttonHeight + S(8);
                PlaceButton(_runVerifyButton, pad, cy, verifyWidth, buttonHeight);
                cy += buttonHeight;
            }
            cy += S(10);
            _installProgressBar.Bounds = new Rectangle(pad, cy, inner, S(8));
            cy += S(8) + S(10);
            var bannerHeight = _installBanner.MeasureHeight(inner);
            _installBanner.Bounds = new Rectangle(pad, cy, inner, bannerHeight);
            cy += bannerHeight;
            var cardHeight = cy + pad;
            _installSummaryCard.Bounds = new Rectangle(0, y, width, cardHeight);
            y += cardHeight + gap;
        }

        // Dati widget.
        {
            var inner = width - pad * 2;
            var cy = pad;
            cy += PlaceWrapped(_installWidgetTitleLabel, pad, cy, inner) + S(10);
            cy = LayoutCopyRow(_addressLabel, _addressFrame, _copyAddressButton, pad, cy, inner) + S(12);
            cy = LayoutCopyRow(_tokenLabel, _tokenFrame, _copyTokenButton, pad, cy, inner) + S(6);
            cy += PlaceWrapped(_tokenHintLabel, pad, cy, inner);
            var cardHeight = cy + pad;
            _installWidgetCard.Bounds = new Rectangle(0, y, width, cardHeight);
            y += cardHeight + gap;
        }

        // Esito verifica leggibile.
        {
            var inner = width - pad * 2;
            var cy = pad;
            cy += PlaceWrapped(_verifyResultsTitleLabel, pad, cy, inner) + S(8);
            var boxHeight = S(104);
            _verifyResultsFrame.Bounds = new Rectangle(pad, cy, inner, boxHeight);
            cy += boxHeight;
            var cardHeight = cy + pad;
            _verifyResultsCard.Bounds = new Rectangle(0, y, width, cardHeight);
            y += cardHeight + gap;
        }

        _installLogSection.SetSurfaceBackColor(WizardTheme.WindowBack);
        var logHeight = _installLogSection.PreferredHeight;
        _installLogSection.Bounds = new Rectangle(0, y, width, logHeight);
        y += logHeight;
        return y;
    }

    private int LayoutFingerprintPage(int width)
    {
        var pad = S(18);
        var gap = S(14);
        var y = 0;
        var actionHeight = _fingerprintActionBanner.MeasureHeight(width);
        _fingerprintActionBanner.Bounds = new Rectangle(0, y, width, actionHeight);
        y += actionHeight + gap;

        // Card "Perché serve".
        {
            var inner = width - pad * 2;
            var cy = pad;
            cy += PlaceWrapped(_fingerprintWhyTitleLabel, pad, cy, inner) + S(6);
            cy += PlaceWrapped(_fingerprintInfoLabel, pad, cy, inner);
            var cardHeight = cy + pad;
            _fingerprintInfoCard.Bounds = new Rectangle(0, y, width, cardHeight);
            y += cardHeight + gap;
        }

        // Card impronta con copia.
        {
            var inner = width - pad * 2;
            var cy = pad;
            cy += PlaceWrapped(_fingerprintTitleLabel, pad, cy, inner) + S(4);
            cy += PlaceWrapped(_fingerprintSubtitleLabel, pad, cy, inner) + S(10);
            var copyWidth = Math.Min(inner, Math.Max(S(150), _copyFingerprintButton.MeasureContentWidth()));
            var refreshWidth = Math.Min(inner, Math.Max(S(100), _refreshFingerprintButton.MeasureContentWidth()));
            var buttonHeight = S(40);
            var frameWidth = inner - copyWidth - refreshWidth - S(20);
            if (frameWidth >= S(200))
            {
                _fingerprintFrame.Bounds = new Rectangle(pad, cy, frameWidth, buttonHeight);
                PlaceButton(_copyFingerprintButton, pad + frameWidth + S(10), cy, copyWidth, buttonHeight);
                PlaceButton(_refreshFingerprintButton, pad + frameWidth + S(10) + copyWidth + S(10), cy, refreshWidth, buttonHeight);
                cy += buttonHeight;
            }
            else
            {
                _fingerprintFrame.Bounds = new Rectangle(pad, cy, inner, buttonHeight);
                cy += buttonHeight + S(8);
                PlaceButton(_copyFingerprintButton, pad, cy, copyWidth, buttonHeight);
                cy += buttonHeight + S(8);
                PlaceButton(_refreshFingerprintButton, pad, cy, refreshWidth, buttonHeight);
                cy += buttonHeight;
            }
            cy += S(8);
            cy += PlaceWrapped(_fingerprintValidityLabel, pad, cy, inner);
            var cardHeight = cy + pad;
            _fingerprintCard.Bounds = new Rectangle(0, y, width, cardHeight);
            y += cardHeight + gap;
        }

        // Card 3 passi.
        {
            var inner = width - pad * 2;
            var cy = pad;
            cy += PlaceWrapped(_fingerprintStepsTitleLabel, pad, cy, inner) + S(8);
            foreach (var row in new[] { _fingerprintStep1Row, _fingerprintStep2Row, _fingerprintStep3Row })
            {
                var rowHeight = row.MeasureHeight(inner);
                row.Bounds = new Rectangle(pad, cy, inner, rowHeight);
                cy += rowHeight + S(2);
            }
            cy += S(8);
            cy += PlaceWrapped(_fingerprintRenewLabel, pad, cy, inner) + S(12);
            var openWidth = Math.Min(inner, Math.Max(S(200), _openPanelButtonFingerprint.MeasureContentWidth()));
            PlaceButton(_openPanelButtonFingerprint, pad, cy, openWidth, S(40));
            cy += S(40);
            var cardHeight = cy + pad;
            _fingerprintStepsCard.Bounds = new Rectangle(0, y, width, cardHeight);
            y += cardHeight + gap;
        }

        _fingerprintLegacySection.SetSurfaceBackColor(WizardTheme.WindowBack);
        var legacyHeight = _fingerprintLegacySection.PreferredHeight;
        _fingerprintLegacySection.Bounds = new Rectangle(0, y, width, legacyHeight);
        y += legacyHeight;
        return y;
    }

    private int LayoutNextStepsPage(int width)
    {
        var pad = S(18);
        var gap = S(14);
        var y = 0;
        var actionHeight = _nextActionBanner.MeasureHeight(width);
        _nextActionBanner.Bounds = new Rectangle(0, y, width, actionHeight);
        y += actionHeight + gap;

        // Dati widget.
        {
            var inner = width - pad * 2;
            var cy = pad;
            cy += PlaceWrapped(_nextWidgetTitleLabel, pad, cy, inner) + S(10);
            cy = LayoutCopyRow(_nextAddressLabel, _nextAddressFrame, _copyNextAddressButton, pad, cy, inner) + S(12);
            cy = LayoutCopyRow(_nextTokenLabel, _nextTokenFrame, _copyNextTokenButton, pad, cy, inner) + S(6);
            cy += PlaceWrapped(_nextTokenHintLabel, pad, cy, inner) + S(12);
            cy = LayoutCopyRow(_nextFingerprintLabel, _nextFingerprintFrame, _copyNextFingerprintButton, pad, cy, inner);
            var cardHeight = cy + pad;
            _nextWidgetCard.Bounds = new Rectangle(0, y, width, cardHeight);
            y += cardHeight + gap;
        }

        // Verifica finale.
        {
            var inner = width - pad * 2;
            var cy = pad;
            cy += PlaceWrapped(_finalVerifyTitleLabel, pad, cy, inner) + S(6);
            cy += PlaceWrapped(_finalVerifyDescriptionLabel, pad, cy, inner) + S(12);
            cy = LayoutFlowButtons(_finalVerifyCard, pad, cy, inner, S(40), _finalVerifyButton, _openPanelButtonNext) + S(12);
            var boxHeight = S(116);
            _finalVerifyFrame.Bounds = new Rectangle(pad, cy, inner, boxHeight);
            cy += boxHeight;
            var cardHeight = cy + pad;
            _finalVerifyCard.Bounds = new Rectangle(0, y, width, cardHeight);
            y += cardHeight;
        }
        return y;
    }

    private int LayoutStepsPage(int width)
    {
        var pad = S(18);
        var gap = S(14);
        var y = 0;
        var actionHeight = _stepsActionBanner.MeasureHeight(width);
        _stepsActionBanner.Bounds = new Rectangle(0, y, width, actionHeight);
        y += actionHeight + gap;

        // Checklist cliccabile.
        {
            var inner = width - pad * 2;
            var cy = pad;
            cy += PlaceWrapped(_stepsChecklistTitleLabel, pad, cy, inner) + S(4);
            cy += PlaceWrapped(_stepsProgressLabel, pad, cy, inner) + S(10);
            foreach (var item in _stepItems)
            {
                var itemHeight = item.MeasureHeight(inner);
                item.Bounds = new Rectangle(pad, cy, inner, itemHeight);
                cy += itemHeight + S(4);
            }
            var cardHeight = cy + pad - S(4);
            _stepsChecklistCard.Bounds = new Rectangle(0, y, width, cardHeight);
            y += cardHeight + gap;
        }

        // Riepilogo senza token (richiudibile).
        {
            var inner = width - pad * 2;
            var cy = pad;
            cy += PlaceWrapped(_stepsSummaryTitleLabel, pad, cy, inner) + S(10);
            cy = LayoutFlowButtons(_stepsSummaryCard, pad, cy, inner, S(40),
                _copySummaryButton, _openPanelButtonSteps, _goMaintenanceButton) + S(12);
            _stepsSummarySection.SetSurfaceBackColor(WizardTheme.Surface);
            var sectionHeight = _stepsSummarySection.PreferredHeight;
            _stepsSummarySection.Bounds = new Rectangle(pad, cy, inner, sectionHeight);
            cy += sectionHeight;
            var cardHeight = cy + pad;
            _stepsSummaryCard.Bounds = new Rectangle(0, y, width, cardHeight);
            y += cardHeight;
        }
        return y;
    }

    private int LayoutMaintenancePage(int width)
    {
        var pad = S(18);
        var gap = S(14);
        var y = 0;
        var actionHeight = _maintActionBanner.MeasureHeight(width);
        _maintActionBanner.Bounds = new Rectangle(0, y, width, actionHeight);
        y += actionHeight + gap;

        // Riepilogo host.
        {
            var inner = width - pad * 2;
            var cy = pad;
            cy += PlaceWrapped(_maintInfoLabel, pad, cy, inner);
            var cardHeight = cy + pad;
            _maintInfoCard.Bounds = new Rectangle(0, y, width, cardHeight);
            y += cardHeight + gap;
        }

        // Azioni.
        {
            var inner = width - pad * 2;
            var cy = pad;
            cy += PlaceWrapped(_maintActionsTitleLabel, pad, cy, inner) + S(10);
            cy = LayoutFlowButtons(_maintActionsCard, pad, cy, inner, S(38),
                _maintVerifyButton, _maintRotateTokenButton, _maintRenewCertButton,
                _maintRestartPawnIoButton, _maintGoToFingerprintButton);
            var cardHeight = cy + pad;
            _maintActionsCard.Bounds = new Rectangle(0, y, width, cardHeight);
            y += cardHeight + gap;
        }

        // Token e stato operazione.
        {
            var inner = width - pad * 2;
            var cy = pad;
            cy += PlaceWrapped(_maintTokenTitleLabel, pad, cy, inner) + S(10);
            cy = LayoutCopyRow(_maintTokenLabel, _maintTokenFrame, _copyMaintTokenButton, pad, cy, inner) + S(6);
            cy += PlaceWrapped(_maintTokenHintLabel, pad, cy, inner) + S(10);
            var bannerHeight = _maintBanner.MeasureHeight(inner);
            _maintBanner.Bounds = new Rectangle(pad, cy, inner, bannerHeight);
            cy += bannerHeight;
            var cardHeight = cy + pad;
            _maintTokenCard.Bounds = new Rectangle(0, y, width, cardHeight);
            y += cardHeight + gap;
        }

        // Zona pericolosa.
        {
            var inner = width - pad * 2;
            var cy = pad;
            cy += PlaceWrapped(_maintDangerTitleLabel, pad, cy, inner) + S(8);
            var checkHeight = _maintRemoveDataCheck.MeasureHeight(inner);
            _maintRemoveDataCheck.Bounds = new Rectangle(pad, cy, inner, checkHeight);
            cy += checkHeight + S(10);
            var buttonWidth = Math.Min(inner, Math.Max(S(220), _maintUninstallButton.MeasureContentWidth()));
            PlaceButton(_maintUninstallButton, pad, cy, buttonWidth, S(40));
            cy += S(40);
            var cardHeight = cy + pad;
            _maintDangerCard.Bounds = new Rectangle(0, y, width, cardHeight);
            y += cardHeight + gap;
        }

        _maintLogSection.SetSurfaceBackColor(WizardTheme.WindowBack);
        var logHeight = _maintLogSection.PreferredHeight;
        _maintLogSection.Bounds = new Rectangle(0, y, width, logHeight);
        y += logHeight;
        return y;
    }
}
