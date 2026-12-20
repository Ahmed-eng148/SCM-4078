#!/usr/bin/env bash
# Runs Service B (gRPC, :5002) then Service A (REST/SOAP/WS, :5001) locally. Ctrl+C stops both.
set -euo pipefail
cd "$(dirname "$0")/.."
: "${Jwt__Key:?Set Jwt__Key first, e.g. export Jwt__Key=\$(openssl rand -hex 32)}"

dotnet run --project src/ServiceB.Capacity &
B_PID=$!
trap 'kill $B_PID 2>/dev/null || true' EXIT
sleep 4
dotnet run --project src/ServiceA.Booking
