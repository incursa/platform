#!/usr/bin/env bash
set -euo pipefail

required=(
  POSTGRES_TEST_RUNNER_CIDR
  POSTGRES_TEST_TARGET_IP
  POSTGRES_TEST_VM_UUID
)

for name in "${required[@]}"; do
  if [[ -z "${!name:-}" ]]; then
    echo "Required environment variable is missing: ${name}" >&2
    exit 64
  fi
done

expected_hostname="${POSTGRES_TEST_HOSTNAME:-postgres-test}"
expected_disk_bytes="${POSTGRES_TEST_DATA_DISK_BYTES:-68719476736}"
credentials_dir="/etc/incursa/postgres-test"
credentials_file="${credentials_dir}/credentials.env"
cluster_config="/etc/postgresql/18/main/conf.d/postgres-test.conf"
cluster_hba="/etc/postgresql/18/main/pg_hba.conf"
data_mount="/var/lib/postgresql"

if [[ "$(hostname --short)" != "${expected_hostname}" && "$(hostname --short)" != "debian-template" ]]; then
  echo "Refusing to provision unexpected host: $(hostname --short)" >&2
  exit 65
fi

actual_uuid="$(tr '[:upper:]' '[:lower:]' </sys/class/dmi/id/product_uuid)"
expected_uuid="$(printf '%s' "${POSTGRES_TEST_VM_UUID}" | tr '[:upper:]' '[:lower:]')"
if [[ "${actual_uuid}" != "${expected_uuid}" ]]; then
  echo "Refusing to provision unexpected VM UUID: ${actual_uuid}" >&2
  exit 66
fi

hostnamectl set-hostname "${expected_hostname}"
if ! grep -qE "^127\.0\.1\.1[[:space:]]+${expected_hostname}([[:space:]]|$)" /etc/hosts; then
  printf '127.0.1.1 %s\n' "${expected_hostname}" >>/etc/hosts
fi

root_device="$(findmnt -n -o SOURCE /)"
root_parent="$(lsblk -no PKNAME "${root_device}" | head -n 1)"
mapfile -t candidate_disks < <(
  lsblk -b -dn -o NAME,SIZE,TYPE |
    awk -v expected="${expected_disk_bytes}" '$2 == expected && $3 == "disk" { print "/dev/" $1 }'
)

if [[ "${#candidate_disks[@]}" -ne 1 ]]; then
  echo "Expected exactly one ${expected_disk_bytes}-byte data disk; found ${#candidate_disks[@]}" >&2
  exit 67
fi

data_disk="${candidate_disks[0]}"
if [[ "${data_disk}" == "/dev/${root_parent}" ]]; then
  echo "Refusing to format the root disk: ${data_disk}" >&2
  exit 68
fi

export DEBIAN_FRONTEND=noninteractive
apt-get update
apt-get install -y xfsprogs

if ! blkid "${data_disk}" >/dev/null 2>&1; then
  mkfs.xfs -f -L pgtest-data "${data_disk}"
fi

data_uuid="$(blkid -s UUID -o value "${data_disk}")"
mkdir -p "${data_mount}"
if ! grep -qF "UUID=${data_uuid} ${data_mount} " /etc/fstab; then
  printf 'UUID=%s %s xfs defaults,noatime 0 2\n' "${data_uuid}" "${data_mount}" >>/etc/fstab
fi
mount "${data_mount}" 2>/dev/null || mount -a

apt-get update
apt-get install -y ca-certificates curl gnupg jq nftables openssl postgresql-common sudo xfsprogs

install -d -m 0755 /usr/share/postgresql-common/pgdg
curl --fail --silent --show-error --location \
  https://www.postgresql.org/media/keys/ACCC4CF8.asc \
  --output /usr/share/postgresql-common/pgdg/apt.postgresql.org.asc
printf '%s\n' \
  'deb [signed-by=/usr/share/postgresql-common/pgdg/apt.postgresql.org.asc] https://apt.postgresql.org/pub/repos/apt trixie-pgdg main' \
  >/etc/apt/sources.list.d/pgdg.list
apt-get update
apt-get install -y postgresql-18 postgresql-client-18 postgresql-contrib-18

install -d -m 0700 "${credentials_dir}"
if [[ ! -f "${credentials_file}" ]]; then
  umask 077
  {
    printf 'POSTGRES_TEST_LIFECYCLE_PASSWORD=%s\n' "$(openssl rand -hex 32)"
    printf 'POSTGRES_TEST_MIGRATOR_PASSWORD=%s\n' "$(openssl rand -hex 32)"
    printf 'POSTGRES_TEST_WORKER_A_PASSWORD=%s\n' "$(openssl rand -hex 32)"
    printf 'POSTGRES_TEST_WORKER_B_PASSWORD=%s\n' "$(openssl rand -hex 32)"
  } >"${credentials_file}"
fi
chmod 0600 "${credentials_file}"
umask 022
# shellcheck disable=SC1090
source "${credentials_file}"

ca_key="${credentials_dir}/ca.key"
ca_cert="${credentials_dir}/ca.crt"
server_key="/etc/postgresql/18/main/server.key"
server_cert="/etc/postgresql/18/main/server.crt"
if [[ ! -f "${ca_cert}" ]]; then
  openssl req -x509 -newkey rsa:3072 -sha256 -nodes -days 825 \
    -subj '/CN=Incursa PostgreSQL Test CA' \
    -keyout "${ca_key}" -out "${ca_cert}"
fi
if [[ ! -f "${server_cert}" ]]; then
  openssl req -newkey rsa:3072 -nodes -sha256 \
    -subj "/CN=${expected_hostname}" \
    -keyout "${server_key}" -out "${credentials_dir}/server.csr"
  cat >"${credentials_dir}/server.ext" <<EOF
subjectAltName=DNS:${expected_hostname},DNS:localhost,IP:127.0.0.1,IP:${POSTGRES_TEST_TARGET_IP}
extendedKeyUsage=serverAuth
keyUsage=digitalSignature,keyEncipherment
EOF
  openssl x509 -req -sha256 -days 825 \
    -in "${credentials_dir}/server.csr" \
    -CA "${ca_cert}" -CAkey "${ca_key}" -CAcreateserial \
    -extfile "${credentials_dir}/server.ext" \
    -out "${server_cert}"
fi
chown postgres:postgres "${server_key}" "${server_cert}"
chmod 0600 "${server_key}"
chmod 0644 "${server_cert}" "${ca_cert}"

cat >"${cluster_config}" <<EOF
listen_addresses = '127.0.0.1,${POSTGRES_TEST_TARGET_IP}'
port = 5432
ssl = on
ssl_cert_file = '${server_cert}'
ssl_key_file = '${server_key}'
password_encryption = 'scram-sha-256'
fsync = on
full_page_writes = on
synchronous_commit = on
max_connections = 100
shared_buffers = '1GB'
statement_timeout = '5min'
idle_in_transaction_session_timeout = '2min'
log_connections = on
log_disconnections = on
log_line_prefix = '%m [%p] %u@%d '
incursa.test_target = 'postgres-test'
EOF

cat >"${cluster_hba}" <<EOF
local   all             postgres                                peer
local   all             all                                     peer
hostssl postgres_test   postgres_test_lifecycle 127.0.0.1/32    scram-sha-256
hostssl postgres_test   postgres_test_migrator  127.0.0.1/32    scram-sha-256
hostssl postgres_test   postgres_test_worker_a  127.0.0.1/32    scram-sha-256
hostssl postgres_test   postgres_test_worker_b  127.0.0.1/32    scram-sha-256
hostssl all             postgres_test_lifecycle ${POSTGRES_TEST_RUNNER_CIDR} scram-sha-256
hostssl postgres_test   postgres_test_migrator  ${POSTGRES_TEST_RUNNER_CIDR} scram-sha-256
hostssl postgres_test   postgres_test_worker_a  ${POSTGRES_TEST_RUNNER_CIDR} scram-sha-256
hostssl postgres_test   postgres_test_worker_b  ${POSTGRES_TEST_RUNNER_CIDR} scram-sha-256
hostnossl all           all                     0.0.0.0/0        reject
host    all             all                     0.0.0.0/0        reject
host    all             all                     ::/0             reject
EOF
chown root:postgres "${cluster_config}" "${cluster_hba}"
chmod 0640 "${cluster_config}" "${cluster_hba}"

systemctl restart postgresql@18-main

sudo -u postgres psql -X -v ON_ERROR_STOP=1 \
  -v lifecycle_password="${POSTGRES_TEST_LIFECYCLE_PASSWORD}" \
  -v migrator_password="${POSTGRES_TEST_MIGRATOR_PASSWORD}" \
  -v worker_a_password="${POSTGRES_TEST_WORKER_A_PASSWORD}" \
  -v worker_b_password="${POSTGRES_TEST_WORKER_B_PASSWORD}" <<'SQL'
SELECT format(
  'CREATE ROLE postgres_test_lifecycle LOGIN CREATEDB CREATEROLE PASSWORD %L',
  :'lifecycle_password')
WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'postgres_test_lifecycle') \gexec
ALTER ROLE postgres_test_lifecycle PASSWORD :'lifecycle_password';

SELECT format(
  'CREATE ROLE postgres_test_migrator LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION PASSWORD %L',
  :'migrator_password')
WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'postgres_test_migrator') \gexec
ALTER ROLE postgres_test_migrator PASSWORD :'migrator_password';

SELECT 'CREATE ROLE postgres_test_runtime NOLOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION'
WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'postgres_test_runtime') \gexec

SELECT format(
  'CREATE ROLE postgres_test_worker_a LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION IN ROLE postgres_test_runtime PASSWORD %L',
  :'worker_a_password')
WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'postgres_test_worker_a') \gexec
ALTER ROLE postgres_test_worker_a PASSWORD :'worker_a_password';

SELECT format(
  'CREATE ROLE postgres_test_worker_b LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION IN ROLE postgres_test_runtime PASSWORD %L',
  :'worker_b_password')
WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'postgres_test_worker_b') \gexec
ALTER ROLE postgres_test_worker_b PASSWORD :'worker_b_password';

SELECT 'CREATE DATABASE postgres_test OWNER postgres_test_migrator'
WHERE NOT EXISTS (SELECT 1 FROM pg_database WHERE datname = 'postgres_test') \gexec
REVOKE CONNECT ON DATABASE postgres FROM PUBLIC;
REVOKE CONNECT ON DATABASE postgres_test FROM PUBLIC;
GRANT CONNECT ON DATABASE postgres TO postgres_test_lifecycle;
GRANT CONNECT ON DATABASE postgres_test TO postgres_test_lifecycle;
GRANT CONNECT ON DATABASE postgres_test TO postgres_test_migrator;
GRANT CONNECT ON DATABASE postgres_test TO postgres_test_runtime;
SQL

sudo -u postgres psql -X -v ON_ERROR_STOP=1 --dbname=postgres_test <<'SQL'
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
CREATE SCHEMA IF NOT EXISTS app AUTHORIZATION postgres_test_migrator;
GRANT USAGE ON SCHEMA app TO postgres_test_runtime;
ALTER DEFAULT PRIVILEGES FOR ROLE postgres_test_migrator IN SCHEMA app
  GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO postgres_test_runtime;
ALTER DEFAULT PRIVILEGES FOR ROLE postgres_test_migrator IN SCHEMA app
  GRANT USAGE, SELECT, UPDATE ON SEQUENCES TO postgres_test_runtime;
SQL

toxiproxy_version='2.13.0'
toxiproxy_deb="/tmp/toxiproxy_${toxiproxy_version}_linux_amd64.deb"
curl --fail --silent --show-error --location \
  "https://github.com/Shopify/toxiproxy/releases/download/v${toxiproxy_version}/toxiproxy_${toxiproxy_version}_linux_amd64.deb" \
  --output "${toxiproxy_deb}"
printf '%s  %s\n' \
  'ec8f80a668b3d62dde42f7bd7690f6819fa2776268ab622eabdef18d8c58b67b' \
  "${toxiproxy_deb}" | sha256sum --check --strict
dpkg -i "${toxiproxy_deb}"

systemctl stop toxiproxy 2>/dev/null || true
cat >/etc/systemd/system/toxiproxy.service <<'EOF'
[Unit]
Description=PostgreSQL test-only fault proxy
After=network-online.target postgresql@18-main.service
Wants=network-online.target

[Service]
Type=simple
ExecStart=/usr/bin/toxiproxy-server -host 127.0.0.1 -port 8474
Restart=on-failure
NoNewPrivileges=true
PrivateTmp=true
ProtectSystem=strict
ProtectHome=true

[Install]
WantedBy=multi-user.target
EOF
systemctl daemon-reload
systemctl enable --now toxiproxy

for _ in $(seq 1 20); do
  if curl --fail --silent http://127.0.0.1:8474/version >/dev/null; then
    break
  fi
  sleep 1
done

curl --fail --silent --show-error -X POST \
  -H 'Content-Type: application/json' \
  -d "{\"name\":\"postgres-test\",\"listen\":\"${POSTGRES_TEST_TARGET_IP}:6543\",\"upstream\":\"127.0.0.1:5432\",\"enabled\":true}" \
  http://127.0.0.1:8474/proxies >/dev/null 2>&1 || \
curl --fail --silent --show-error -X POST \
  -H 'Content-Type: application/json' \
  -d "{\"name\":\"postgres-test\",\"listen\":\"${POSTGRES_TEST_TARGET_IP}:6543\",\"upstream\":\"127.0.0.1:5432\",\"enabled\":true}" \
  http://127.0.0.1:8474/proxies/postgres-test >/dev/null

cat >/etc/nftables.d-postgres-test.nft <<EOF
table inet postgres_test {
  chain input {
    type filter hook input priority -10; policy accept;
    iifname "lo" accept
    tcp dport { 5432, 6543 } ip saddr != ${POSTGRES_TEST_RUNNER_CIDR} drop
  }
}
EOF
if ! grep -qF 'include "/etc/nftables.d-postgres-test.nft"' /etc/nftables.conf; then
  printf '\ninclude "/etc/nftables.d-postgres-test.nft"\n' >>/etc/nftables.conf
fi
systemctl enable --now nftables
nft -f /etc/nftables.conf

install -m 0755 /dev/stdin /usr/local/sbin/postgres-test-fault <<'EOF'
#!/usr/bin/env bash
set -euo pipefail

if [[ "${1:-}" != "--confirm" || "${2:-}" != "postgres-test" ]]; then
  echo 'Usage: postgres-test-fault --confirm postgres-test <status|restart|stop|start|terminate-workers|ack-delay|proxy-down|proxy-up|proxy-reset>' >&2
  exit 64
fi
action="${3:-}"
expected_uuid='__POSTGRES_TEST_VM_UUID__'
actual_uuid="$(tr '[:upper:]' '[:lower:]' </sys/class/dmi/id/product_uuid)"
if [[ "$(hostname --short)" != "postgres-test" || "${actual_uuid}" != "${expected_uuid}" ]]; then
  echo 'Target identity check failed; refusing fault action.' >&2
  exit 65
fi

case "${action}" in
  status)
    systemctl --no-pager status postgresql@18-main toxiproxy
    ;;
  restart|stop|start)
    systemctl "${action}" postgresql@18-main
    ;;
  terminate-workers)
    sudo -u postgres psql -X -v ON_ERROR_STOP=1 -Atc \
      "select pg_terminate_backend(pid) from pg_stat_activity where usename in ('postgres_test_worker_a','postgres_test_worker_b') and pid <> pg_backend_pid();"
    ;;
  ack-delay)
    curl --fail --silent --show-error -X POST -H 'Content-Type: application/json' \
      -d '{"name":"commit-ack-delay","type":"latency","stream":"downstream","toxicity":1,"attributes":{"latency":5000,"jitter":0}}' \
      http://127.0.0.1:8474/proxies/postgres-test/toxics >/dev/null
    ;;
  proxy-down)
    curl --fail --silent --show-error -X POST -H 'Content-Type: application/json' \
      -d '{"enabled":false}' http://127.0.0.1:8474/proxies/postgres-test >/dev/null
    ;;
  proxy-up)
    curl --fail --silent --show-error -X POST -H 'Content-Type: application/json' \
      -d '{"enabled":true}' http://127.0.0.1:8474/proxies/postgres-test >/dev/null
    ;;
  proxy-reset)
    curl --fail --silent --show-error -X POST -H 'Content-Type: application/json' \
      -d '{"enabled":true}' http://127.0.0.1:8474/proxies/postgres-test >/dev/null
    while read -r toxic; do
      [[ -z "${toxic}" ]] && continue
      curl --fail --silent --show-error -X DELETE \
        "http://127.0.0.1:8474/proxies/postgres-test/toxics/${toxic}" >/dev/null
    done < <(curl --fail --silent http://127.0.0.1:8474/proxies/postgres-test/toxics | jq -r '.[].name')
    ;;
  *)
    echo "Unsupported fault action: ${action}" >&2
    exit 64
    ;;
esac
EOF
sed -i "s/__POSTGRES_TEST_VM_UUID__/${expected_uuid}/" /usr/local/sbin/postgres-test-fault

cat >/etc/sudoers.d/postgres-test-fault <<'EOF'
samuel ALL=(root) NOPASSWD: /usr/local/sbin/postgres-test-fault --confirm postgres-test status
samuel ALL=(root) NOPASSWD: /usr/local/sbin/postgres-test-fault --confirm postgres-test restart
samuel ALL=(root) NOPASSWD: /usr/local/sbin/postgres-test-fault --confirm postgres-test stop
samuel ALL=(root) NOPASSWD: /usr/local/sbin/postgres-test-fault --confirm postgres-test start
samuel ALL=(root) NOPASSWD: /usr/local/sbin/postgres-test-fault --confirm postgres-test terminate-workers
samuel ALL=(root) NOPASSWD: /usr/local/sbin/postgres-test-fault --confirm postgres-test ack-delay
samuel ALL=(root) NOPASSWD: /usr/local/sbin/postgres-test-fault --confirm postgres-test proxy-down
samuel ALL=(root) NOPASSWD: /usr/local/sbin/postgres-test-fault --confirm postgres-test proxy-up
samuel ALL=(root) NOPASSWD: /usr/local/sbin/postgres-test-fault --confirm postgres-test proxy-reset
EOF
chmod 0440 /etc/sudoers.d/postgres-test-fault
visudo --check

cat >"${credentials_dir}/target.json" <<EOF
{
  "hostname": "${expected_hostname}",
  "vmUuid": "${expected_uuid}",
  "postgresVersion": "$(sudo -u postgres psql -X -Atc 'show server_version')",
  "database": "postgres_test",
  "directPort": 5432,
  "faultProxyPort": 6543,
  "runnerCidr": "${POSTGRES_TEST_RUNNER_CIDR}",
  "dataMount": "${data_mount}"
}
EOF
chmod 0644 "${credentials_dir}/target.json"

echo "PostgreSQL test environment provisioned on ${expected_hostname}."
