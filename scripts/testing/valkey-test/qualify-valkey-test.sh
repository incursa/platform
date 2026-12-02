#!/usr/bin/env bash
set -euo pipefail

: "${VALKEY_TEST_EXPECTED_UUID:?}"
: "${VALKEY_TEST_TARGET_IP:?}"
[[ "$(hostname)" == "valkey-test" ]]
[[ "$(tr '[:upper:]' '[:lower:]' </sys/class/dmi/id/product_uuid)" == "$(printf '%s' "$VALKEY_TEST_EXPECTED_UUID" | tr '[:upper:]' '[:lower:]')" ]]
source /etc/incursa/valkey-test/credentials.env

cli_a=(valkey-cli --tls --cacert /etc/valkey/tls/ca.crt -t 3 -h "$VALKEY_TEST_TARGET_IP" -p 6380 --user app_a -a "$VALKEY_TEST_APP_A_PASSWORD" --no-auth-warning)
cli_b=(valkey-cli --tls --cacert /etc/valkey/tls/ca.crt -t 3 -h "$VALKEY_TEST_TARGET_IP" -p 6380 --user app_b -a "$VALKEY_TEST_APP_B_PASSWORD" --no-auth-warning)
cli_operator=(valkey-cli --tls --cacert /etc/valkey/tls/ca.crt -t 3 -h "$VALKEY_TEST_TARGET_IP" -p 6380 --user operator -a "$VALKEY_TEST_OPERATOR_PASSWORD" --no-auth-warning)

client_a="$("${cli_a[@]}" CLIENT ID)"
client_b="$("${cli_a[@]}" CLIENT ID)"
[[ "$client_a" != "$client_b" ]]

"${cli_a[@]}" SET app:a:expiry value PX 500 >/dev/null
sleep 1
[[ "$("${cli_a[@]}" EXISTS app:a:expiry)" == 0 ]]
"${cli_a[@]}" SET app:a:invalidate value >/dev/null
"${cli_a[@]}" UNLINK app:a:invalidate >/dev/null
[[ "$("${cli_a[@]}" EXISTS app:a:invalidate)" == 0 ]]

cross_acl_result="$("${cli_b[@]}" GET app:a:private 2>&1 || true)"
[[ "$cross_acl_result" == *NOPERM* ]]
unauthenticated_result="$(valkey-cli --tls --cacert /etc/valkey/tls/ca.crt -t 3 -h "$VALKEY_TEST_TARGET_IP" -p 6380 PING 2>&1 || true)"
[[ "$unauthenticated_result" == *NOAUTH* ]]

"${cli_a[@]}" SET app:a:restart retained >/dev/null
systemctl restart valkey-server.service
[[ "$("${cli_a[@]}" EXISTS app:a:restart)" == 0 ]]

before_evicted="$("${cli_operator[@]}" INFO stats | awk -F: '/^evicted_keys:/{gsub("\r","",$2);print $2}')"
"${cli_operator[@]}" CONFIG SET maxmemory 16777216 >/dev/null
payload="$(head -c 65536 /dev/zero | tr '\0' x)"
for i in $(seq 1 400); do "${cli_a[@]}" SET "app:a:evict:$i" "$payload" >/dev/null; done
after_evicted="$("${cli_operator[@]}" INFO stats | awk -F: '/^evicted_keys:/{gsub("\r","",$2);print $2}')"
(( after_evicted > before_evicted ))
"${cli_operator[@]}" CONFIG SET maxmemory 536870912 >/dev/null

systemctl stop valkey-server.service
if "${cli_a[@]}" GET app:a:outage >/dev/null 2>&1; then
  echo 'client command unexpectedly succeeded during outage' >&2
  exit 1
fi
systemctl start valkey-server.service
"${cli_a[@]}" SET app:a:reconstructed yes EX 30 >/dev/null
[[ "$("${cli_a[@]}" GET app:a:reconstructed)" == yes ]]

version="$("${cli_operator[@]}" INFO server | awk -F: '/^valkey_version:/{gsub("\r","",$2);print $2}')"
used_memory="$("${cli_operator[@]}" INFO memory | awk -F: '/^used_memory:/{gsub("\r","",$2);print $2}')"
cat <<EOF
{"target":"valkey-test","vmId":131,"endpoint":"$VALKEY_TEST_TARGET_IP:6380","tls":true,"aclIsolation":true,"clientA":"$client_a","clientB":"$client_b","expiry":true,"invalidation":true,"restartCleared":true,"evictedKeysBefore":$before_evicted,"evictedKeysAfter":$after_evicted,"outageObserved":true,"reconstruction":true,"persistence":false,"maxmemoryBytes":536870912,"maxmemoryPolicy":"allkeys-lru","valkeyVersion":"$version","usedMemoryBytes":$used_memory}
EOF
