# SCM-4078 Final Evidence Summary

- **Services:** `ServiceB.Capacity` (gRPC, port `5002`) & `ServiceA.Booking` (REST/JWT, SOAP 1.1, WebSocket, port `5001`)
- **REST & JWT Auth:** Verified (`auth-tests-fixed.txt`, `booking-1.json`, `booking-2.json`, `booking-overlimit.txt`, `openapi-paths.txt`)
- **gRPC & SOAP 1.1:** Verified (`soap-wsdl.xml`, `soap-valid.xml` -> 200 OK, `soap-fault.xml` -> 400 Bad Request SOAP Fault, `grpc-fail.txt`)
- **WebSocket (`/ws/bookings`):** Verified subscribe `ack` and validation `error` (`ws-evidence.json`)
- **Containers & K8s & CI:** Added `src/ServiceB.Capacity/Dockerfile`, `src/ServiceA.Booking/Dockerfile`, `docker-compose.yml`, `k8s/scm-4078.yaml`, and `.github/workflows/ci.yml`
