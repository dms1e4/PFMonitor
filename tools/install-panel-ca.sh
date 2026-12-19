#!/usr/bin/env bash
# Installa sul Raspberry Pi (pannello HomeCanvas) il solo certificato pubblico
# della CA locale del PC Windows, aggiorna il trust store di sistema, verifica
# la catena con openssl verify e riavvia HomeCanvas se il servizio utente esiste.
#
# Uso: install-panel-ca.sh [PERCORSO_CA_PUBBLICA]
# Predefinito: /tmp/pfmonitor-ca.crt
#
# Lo script e' idempotente, non richiede ne' salva chiavi private e non accetta
# file che contengono chiavi private.

set -euo pipefail

CA_SOURCE="${1:-/tmp/pfmonitor-ca.crt}"
if [ "$#" -gt 1 ]; then
    echo "Uso: $0 [PERCORSO_CA_PUBBLICA]" >&2
    exit 2
fi

fail() {
    echo "ERRORE: $*" >&2
    exit 1
}

if [ "$(id -u)" -eq 0 ]; then
    SUDO=()
else
    command -v sudo >/dev/null 2>&1 || fail "sudo non disponibile: eseguire come utente con privilegi amministrativi o come root."
    SUDO=(sudo)
fi
command -v openssl >/dev/null 2>&1 || fail "openssl non installato sul Pi."

if [ ! -f "$CA_SOURCE" ]; then
    fail "certificato CA pubblico non trovato: $CA_SOURCE. Copiare ca.crt sul Pi con il comando scp del riepilogo."
fi
if [ ! -r "$CA_SOURCE" ]; then
    fail "certificato CA pubblico non leggibile: $CA_SOURCE."
fi

if grep -q -- 'PRIVATE KEY-----' "$CA_SOURCE"; then
    fail "il file contiene una chiave privata. Copiare sul Pi solo il certificato pubblico ca.crt; nessuna chiave privata deve essere trasferita."
fi

begin_count="$(grep -c -- '-----BEGIN CERTIFICATE-----' "$CA_SOURCE" || true)"
end_count="$(grep -c -- '-----END CERTIFICATE-----' "$CA_SOURCE" || true)"
if [ "$begin_count" -ne 1 ] || [ "$end_count" -ne 1 ]; then
    fail "il file deve contenere un solo certificato pubblico PEM della CA (trovati BEGIN=$begin_count END=$end_count)."
fi

if ! openssl x509 -in "$CA_SOURCE" -noout >/dev/null 2>&1; then
    fail "il file non e' un certificato X.509 PEM valido: $CA_SOURCE."
fi
certificate_text="$(openssl x509 -in "$CA_SOURCE" -noout -text 2>/dev/null || true)"
if ! printf '%s\n' "$certificate_text" | grep -q 'CA:TRUE'; then
    fail "il certificato non e' una CA (basicConstraints CA:TRUE mancante): usare il certificato pubblico della CA esportato dall'installer."
fi
if ! openssl x509 -in "$CA_SOURCE" -noout -checkend 0 >/dev/null 2>&1; then
    fail "la CA in $CA_SOURCE e' scaduta: ruotare la CA sul PC Windows e copiare il nuovo ca.crt."
fi
if ! openssl x509 -in "$CA_SOURCE" -noout -checkend 2592000 >/dev/null 2>&1; then
    echo "AVVISO: la CA scade entro 30 giorni; pianificare la rotazione sul PC Windows e reinstallarla sul Pi."
fi

fingerprint="$(openssl x509 -in "$CA_SOURCE" -noout -fingerprint -sha256 2>/dev/null | sed 's/^.*=//')"
echo "CA pubblica da installare: $CA_SOURCE"
echo "Impronta SHA-256 CA: $fingerprint"

CA_DIR="/usr/local/share/ca-certificates"
CA_DEST="$CA_DIR/pfmonitor-host-ca.crt"
CA_BUNDLE="/etc/ssl/certs/ca-certificates.crt"

if [ ! -d "$CA_DIR" ]; then
    "${SUDO[@]}" mkdir -p "$CA_DIR"
fi

temp_path="$("${SUDO[@]}" mktemp "$CA_DIR/.pfmonitor-host-ca.XXXXXX")"
cleanup() {
    if [ -n "${temp_path:-}" ] && [ -e "$temp_path" ]; then
        "${SUDO[@]}" rm -f "$temp_path" || true
    fi
}
trap cleanup EXIT

"${SUDO[@]}" install -o root -g root -m 0644 "$CA_SOURCE" "$temp_path"
"${SUDO[@]}" mv -f "$temp_path" "$CA_DEST"
temp_path=""

echo "Certificato pubblico installato in $CA_DEST (root:root 0644)."

if ! "${SUDO[@]}" update-ca-certificates; then
    fail "update-ca-certificates non riuscito: controllare i permessi e lo stato di /usr/local/share/ca-certificates."
fi

if [ ! -r "$CA_BUNDLE" ]; then
    fail "bundle CA di sistema non trovato: $CA_BUNDLE."
fi

if ! verify_output="$(openssl verify -CAfile "$CA_BUNDLE" "$CA_DEST" 2>&1)"; then
    fail "openssl verify con il trust store di sistema non riuscito per $CA_DEST: $verify_output"
fi
if ! openssl verify -CAfile "$CA_DEST" "$CA_DEST" >/dev/null 2>&1; then
    fail "openssl verify della CA installata non riuscito: $CA_DEST."
fi
echo "Verifica catena openssl: $verify_output"

SERVICE_NAME="${PFMONITOR_HOMECANVAS_SERVICE:-homecanvas.service}"
if [ "$(id -u)" -eq 0 ]; then
    TARGET_USER="${SUDO_USER:-$(id -un)}"
else
    TARGET_USER="$(id -un)"
fi
TARGET_UID="$(id -u "$TARGET_USER")"
RUNTIME_DIR="${XDG_RUNTIME_DIR:-/run/user/$TARGET_UID}"

run_user_systemctl() {
    if [ "$(id -u)" -eq "$TARGET_UID" ]; then
        XDG_RUNTIME_DIR="$RUNTIME_DIR" DBUS_SESSION_BUS_ADDRESS="${DBUS_SESSION_BUS_ADDRESS:-unix:path=$RUNTIME_DIR/bus}" systemctl --user "$@"
    elif command -v sudo >/dev/null 2>&1; then
        sudo -u "$TARGET_USER" env XDG_RUNTIME_DIR="$RUNTIME_DIR" DBUS_SESSION_BUS_ADDRESS="${DBUS_SESSION_BUS_ADDRESS:-unix:path=$RUNTIME_DIR/bus}" systemctl --user "$@"
    else
        runuser -u "$TARGET_USER" -- env XDG_RUNTIME_DIR="$RUNTIME_DIR" DBUS_SESSION_BUS_ADDRESS="${DBUS_SESSION_BUS_ADDRESS:-unix:path=$RUNTIME_DIR/bus}" systemctl --user "$@"
    fi
}

restart_user_service() {
    if [ "$(id -u)" -eq "$TARGET_UID" ]; then
        XDG_RUNTIME_DIR="$RUNTIME_DIR" DBUS_SESSION_BUS_ADDRESS="${DBUS_SESSION_BUS_ADDRESS:-unix:path=$RUNTIME_DIR/bus}" systemctl --user restart "$SERVICE_NAME"
    else
        run_user_systemctl restart "$SERVICE_NAME"
    fi
}

service_present=0
if command -v systemctl >/dev/null 2>&1; then
    if run_user_systemctl cat "$SERVICE_NAME" >/dev/null 2>&1; then
        service_present=1
    else
        target_home="$(getent passwd "$TARGET_USER" 2>/dev/null | cut -d: -f6 || true)"
        if [ -n "$target_home" ] && [ -f "$target_home/.config/systemd/user/$SERVICE_NAME" ]; then
            service_present=1
        fi
    fi
fi

if ! command -v systemctl >/dev/null 2>&1; then
    echo "systemctl non disponibile: riavvio di HomeCanvas saltato."
elif [ "$service_present" -eq 0 ]; then
    echo "Servizio systemd utente $SERVICE_NAME non presente: riavvio di HomeCanvas saltato."
else
    if ! restart_user_service; then
        fail "riavvio di $SERVICE_NAME non riuscito. Eseguire come utente del pannello: systemctl --user restart $SERVICE_NAME"
    fi
    active=0
    for _ in 1 2 3 4 5 6 7 8 9 10; do
        if run_user_systemctl is-active --quiet "$SERVICE_NAME"; then
            active=1
            break
        fi
        sleep 0.5
    done
    if [ "$active" -ne 1 ]; then
        fail "$SERVICE_NAME non e' attivo dopo il riavvio. Controllare: journalctl --user -u $SERVICE_NAME"
    fi
    echo "HomeCanvas riavviato: $SERVICE_NAME attivo."
fi

echo "OK: certificato pubblico CA installato in $CA_DEST, trust store aggiornato e catena verificata con openssl verify."
