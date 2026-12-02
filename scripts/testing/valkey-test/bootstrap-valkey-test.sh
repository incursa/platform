#!/usr/bin/env bash
set -euo pipefail

: "${VALKEY_TEST_EXPECTED_UUID:?}"
: "${VALKEY_TEST_TARGET_IP:?}"
: "${VALKEY_TEST_RUNNER_CIDR:?}"

actual_uuid="$(tr '[:upper:]' '[:lower:]' </sys/class/dmi/id/product_uuid)"
expected_uuid="$(printf '%s' "$VALKEY_TEST_EXPECTED_UUID" | tr '[:upper:]' '[:lower:]')"
[[ "$actual_uuid" == "$expected_uuid" ]]

hostnamectl set-hostname valkey-test
if grep -q '^127\.0\.1\.1' /etc/hosts; then
  sed -i -E 's/^127\.0\.1\.1.*/127.0.1.1 valkey-test/' /etc/hosts
else
  printf '127.0.1.1 valkey-test\n' >> /etc/hosts
fi
export DEBIAN_FRONTEND=noninteractive
apt-get update
apt-get install -y --no-install-recommends valkey-server openssl nftables

install -d -m 0700 /etc/incursa/valkey-test
install -d -o valkey -g valkey -m 0750 /etc/valkey/tls

if [[ ! -f /etc/incursa/valkey-test/credentials.env ]]; then
  umask 077
  printf 'VALKEY_TEST_APP_A_PASSWORD=%s\n' "$(openssl rand -base64 36 | tr -d '\n')" > /etc/incursa/valkey-test/credentials.env
  printf 'VALKEY_TEST_APP_B_PASSWORD=%s\n' "$(openssl rand -base64 36 | tr -d '\n')" >> /etc/incursa/valkey-test/credentials.env
  printf 'VALKEY_TEST_OPERATOR_PASSWORD=%s\n' "$(openssl rand -base64 36 | tr -d '\n')" >> /etc/incursa/valkey-test/credentials.env
fi
if ! grep -q '^VALKEY_TEST_OPERATOR_PASSWORD=' /etc/incursa/valkey-test/credentials.env; then
  printf 'VALKEY_TEST_OPERATOR_PASSWORD=%s\n' "$(openssl rand -base64 36 | tr -d '\n')" >> /etc/incursa/valkey-test/credentials.env
fi
chmod 0600 /etc/incursa/valkey-test/credentials.env
source /etc/incursa/valkey-test/credentials.env

if [[ ! -f /etc/valkey/tls/ca.crt ]]; then
  openssl req -x509 -newkey rsa:3072 -sha256 -days 365 -nodes \
    -subj '/CN=Incursa valkey-test CA' \
    -keyout /etc/incursa/valkey-test/ca.key -out /etc/valkey/tls/ca.crt
  openssl req -newkey rsa:3072 -nodes -subj '/CN=valkey-test' \
    -keyout /etc/valkey/tls/server.key -out /tmp/valkey-test.csr
  cat >/tmp/valkey-test.ext <<EOF
subjectAltName=DNS:valkey-test,IP:$VALKEY_TEST_TARGET_IP
extendedKeyUsage=serverAuth
EOF
  openssl x509 -req -in /tmp/valkey-test.csr \
    -CA /etc/valkey/tls/ca.crt -CAkey /etc/incursa/valkey-test/ca.key -CAcreateserial \
    -days 365 -sha256 -extfile /tmp/valkey-test.ext -out /etc/valkey/tls/server.crt
  rm -f /tmp/valkey-test.csr /tmp/valkey-test.ext
fi
chown valkey:valkey /etc/valkey/tls/server.crt /etc/valkey/tls/server.key /etc/valkey/tls/ca.crt
chmod 0640 /etc/valkey/tls/server.crt /etc/valkey/tls/server.key
chmod 0644 /etc/valkey/tls/ca.crt

cat >/etc/valkey/users.acl <<EOF
user default off
user app_a on >$VALKEY_TEST_APP_A_PASSWORD ~app:a:* &app:a:* +@all -@admin -@dangerous
user app_b on >$VALKEY_TEST_APP_B_PASSWORD ~app:b:* &app:b:* +@all -@admin -@dangerous
user operator on >$VALKEY_TEST_OPERATOR_PASSWORD ~* +ping +info +client|id +config|get +config|set
EOF
chown valkey:valkey /etc/valkey/users.acl
chmod 0640 /etc/valkey/users.acl

cat >/etc/valkey/valkey.conf <<EOF
bind 0.0.0.0
protected-mode yes
port 0
tls-port 6380
tls-cert-file /etc/valkey/tls/server.crt
tls-key-file /etc/valkey/tls/server.key
tls-ca-cert-file /etc/valkey/tls/ca.crt
tls-auth-clients no
aclfile /etc/valkey/users.acl
supervised systemd
daemonize no
dir /var/lib/valkey
logfile ""
save ""
appendonly no
maxmemory 512mb
maxmemory-policy allkeys-lru
maxclients 100
timeout 300
tcp-keepalive 60
EOF

cat >/usr/local/sbin/valkey-test-firewall <<EOF
#!/usr/bin/env bash
set -euo pipefail
nft list table inet incursa_valkey_test >/dev/null 2>&1 || nft add table inet incursa_valkey_test
nft 'add chain inet incursa_valkey_test input { type filter hook input priority 0; policy accept; }' 2>/dev/null || true
nft flush chain inet incursa_valkey_test input
nft add rule inet incursa_valkey_test input ip saddr $VALKEY_TEST_RUNNER_CIDR tcp dport 6380 accept
nft add rule inet incursa_valkey_test input ip saddr $VALKEY_TEST_TARGET_IP tcp dport 6380 accept
nft add rule inet incursa_valkey_test input ip saddr 127.0.0.1 tcp dport 6380 accept
nft add rule inet incursa_valkey_test input tcp dport 6380 drop
EOF
chmod 0755 /usr/local/sbin/valkey-test-firewall

cat >/etc/systemd/system/valkey-test-firewall.service <<EOF
[Unit]
Description=PF-C21 valkey-test network boundary
Before=valkey-server.service
[Service]
Type=oneshot
ExecStart=/usr/local/sbin/valkey-test-firewall
RemainAfterExit=yes
[Install]
WantedBy=multi-user.target
EOF

systemctl daemon-reload
systemctl enable valkey-test-firewall.service valkey-server.service
systemctl restart valkey-test-firewall.service
systemctl restart valkey-server.service
systemctl is-active --quiet valkey-server.service
valkey-cli --tls --cacert /etc/valkey/tls/ca.crt -t 3 -h "$VALKEY_TEST_TARGET_IP" -p 6380 \
  --user app_a -a "$VALKEY_TEST_APP_A_PASSWORD" --no-auth-warning PING | grep -qx PONG

printf 'valkey-test bootstrap complete: uuid=%s endpoint=%s:6380\n' "$actual_uuid" "$VALKEY_TEST_TARGET_IP"
