# SCM-4078 — Events: Booking / Ticket capacity

| Item | Value |
| --- | --- |
| Assignment number (N) | **4078** |
| Project | Events — Service A: Booking (transactions), Service B: Ticket capacity |
| Business rule | Reserve **no more than 3 seats per booking** (create and update) |
| Initial capacity | `4078-R1` = **4098**, `4078-R2` = **4103**, `4078-R3` = **4108** |
| Kubernetes namespace | `scm-4078` |
| Images | `scm-4078-booking:<version>`, `scm-4078-capacity:<version>` |

Config file: [`assignment-config.json`](assignment-config.json).

## Architecture
- **Service B** (`src/ServiceB.Capacity`) — owns capacity; gRPC only (HTTP/2, port 5002).
- **Service A** (`src/ServiceA.Booking`) — owns bookings; REST + Swagger (HTTP/1.1, port 5001); SOAP and WebSocket are added to the same service. Reads/changes capacity **only** through Service B via gRPC.
- Contract: [`protos/capacity.proto`](protos/capacity.proto). Storage is in-memory, one replica each.

## Dependency versions
> TODO: after the first successful restore run `dotnet --version` and `dotnet list package` and paste the output here.

## Setup and run locally
```bash
export Jwt__Key=$(openssl rand -hex 32)      # runtime secret, never committed
./scripts/run-local.sh                        # starts B then A
# Swagger UI: http://localhost:5001/swagger
```

## Tokens (dummy accounts)
```bash
ADMIN=$(python3 tools/gen_token.py --role admin)
USER=$(python3 tools/gen_token.py --role user)
```

## REST quick tests
```bash
curl -s -X POST localhost:5001/api/bookings -H "Authorization: Bearer $USER" -H 'Content-Type: application/json' \
  -d '{"resourceId":"4078-R1","customerName":"Test User","seats":2}'
curl -s -X DELETE localhost:5001/api/bookings/<id> -H "Authorization: Bearer $USER" -o /dev/null -w '%{http_code}\n'   # 403
curl -s -X DELETE localhost:5001/api/bookings/<id> -H "Authorization: Bearer $ADMIN" -o /dev/null -w '%{http_code}\n'  # 204
```
Reset data: `curl -X POST localhost:5001/api/admin/reset -H "Authorization: Bearer $ADMIN"`

## Status codes
`201` created · `200` ok · `204` deleted/reset · `400` validation or business-rule violation · `401` missing/invalid token · `403` valid token but not admin · `404` unknown booking · `409` insufficient capacity / already cancelled · `503` capacity service unavailable (no change made).

## TODO (remaining tasks)
SOAP (Task 3), WebSocket (Task 4), Dockerfiles / Kubernetes / pipeline (Task 6), tests and evidence (Task 7), sources of external code.

## Sources of external code
NuGet packages listed above; AI assistance used for scaffolding (declare per course policy).
