#!/usr/bin/env bash
# Test automatico di tools/install-panel-ca.sh su Linux (usato dalla CI).
# Usa solo un certificato CA di test temporaneo e ripristina il trust store.

set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
script="$repo_root/tools/install-panel-ca.sh"
ca_dest="/usr/local/share/ca-certificates/pfmonitor-host-ca.crt"

if [ "$(id -u)" -eq 0 ]; then
    SUDO=()
else
    SUDO=(sudo)
fi

tmp="$(mktemp -d)"
cleanup() {
    "${SUDO[@]}" rm -f "$ca_dest" >/dev/null 2>&1 || true
    "${SUDO[@]}" update-ca-certificates --fresh >/dev/null 2>&1 || true
    rm -rf "$tmp"
}
trap cleanup EXIT

command -v openssl >/dev/null 2>&1 || { echo "openssl richiesto per il test" >&2; exit 1; }

# Certificato CA di test pubblico; la chiave privata resta solo in /tmp e viene rimossa.
openssl req -x509 -newkey rsa:2048 -nodes -sha256 -days 2 \
    -subj "/CN=PFMonitor Test CA" \
    -addext "basicConstraints=critical,CA:TRUE" \
    -addext "keyUsage=critical,keyCertSign,cRLSign" \
    -keyout "$tmp/ca.key" -out "$tmp/ca.crt" >/dev/null 2>&1

openssl req -x509 -newkey rsa:2048 -nodes -sha256 -days 2 \
    -subj "/CN=PFMonitor Not A CA" \
    -addext "basicConstraints=critical,CA:FALSE" \
    -keyout "$tmp/leaf.key" -out "$tmp/leaf.crt" >/dev/null 2>&1

# Rifiuta un file contenente una chiave privata, senza installarlo.
cp "$tmp/ca.key" "$tmp/private.crt"
if bash "$script" "$tmp/private.crt" >/dev/null 2>&1; then
    echo "FAIL: lo script ha accettato un file con chiave privata" >&2
    exit 1
fi
if [ -e "$ca_dest" ]; then
    echo "FAIL: certificato installato dopo input con chiave privata" >&2
    exit 1
fi

# Rifiuta un certificato che non sia una CA.
if bash "$script" "$tmp/leaf.crt" >/dev/null 2>&1; then
    echo "FAIL: lo script ha accettato un certificato non CA" >&2
    exit 1
fi
if [ -e "$ca_dest" ]; then
    echo "FAIL: certificato installato dopo input non CA" >&2
    exit 1
fi

# Prima installazione.
bash "$script" "$tmp/ca.crt"
[ -f "$ca_dest" ] || { echo "FAIL: certificato CA non installato" >&2; exit 1; }
[ "$(stat -c '%a' "$ca_dest")" = "644" ] || { echo "FAIL: permessi inattesi su $ca_dest" >&2; exit 1; }
openssl verify -CAfile /etc/ssl/certs/ca-certificates.crt "$ca_dest" | grep -q ': OK'
sha_before="$(sha256sum "$ca_dest" | awk '{ print $1 }')"

# Seconda esecuzione idempotente.
bash "$script" "$tmp/ca.crt"
sha_after="$(sha256sum "$ca_dest" | awk '{ print $1 }')"
[ "$sha_before" = "$sha_after" ] || { echo "FAIL: contenuto cambiato alla seconda esecuzione" >&2; exit 1; }
count="$(find /usr/local/share/ca-certificates -maxdepth 1 -name 'pfmonitor-host-ca*' | wc -l | tr -d ' ')"
[ "$count" = "1" ] || { echo "FAIL: file duplicati trovati ($count)" >&2; exit 1; }
if find /usr/local/share/ca-certificates -maxdepth 1 -name '.pfmonitor-host-ca.*' | grep -q .; then
    echo "FAIL: file temporanei residui" >&2
    exit 1
fi
if grep -q -- 'PRIVATE KEY' "$ca_dest"; then
    echo "FAIL: il certificato installato contiene una chiave privata" >&2
    exit 1
fi

echo "PASS test install-panel-ca.sh"
