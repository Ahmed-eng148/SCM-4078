#!/usr/bin/env python3
"""Local JWT generator for the SCM assignment (HS256, standard library only, dummy accounts).

Examples:
  export Jwt__Key='<same secret the service runs with>'
  python3 tools/gen_token.py --role admin            # valid admin token
  python3 tools/gen_token.py --role user             # valid non-admin token (expect 403 on PUT/DELETE)
  python3 tools/gen_token.py --ttl -60               # already expired token (expect 401)
  python3 tools/gen_token.py --bad-signature         # signed with the wrong key (expect 401)
  python3 tools/gen_token.py --audience wrong-aud    # wrong audience (expect 401)
  python3 tools/gen_token.py --issuer wrong-iss      # wrong issuer (expect 401)
"""
import argparse, base64, hashlib, hmac, json, os, sys, time, uuid


def b64(data: bytes) -> str:
    return base64.urlsafe_b64encode(data).rstrip(b"=").decode()


def main() -> int:
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--role", choices=["admin", "user"], default="user")
    p.add_argument("--sub", default=None, help="subject (default: dummy-<role>)")
    p.add_argument("--issuer", default="scm-4078-auth")
    p.add_argument("--audience", default="scm-4078-api")
    p.add_argument("--ttl", type=int, default=3600, help="seconds until expiry (negative = expired)")
    p.add_argument("--key", default=os.environ.get("Jwt__Key"), help="HMAC secret (default: env Jwt__Key)")
    p.add_argument("--bad-signature", action="store_true", help="sign with a different key")
    a = p.parse_args()

    if not a.key:
        print("error: set env var Jwt__Key or pass --key", file=sys.stderr)
        return 2
    key = ("not-the-real-key-" + a.key[::-1]) if a.bad_signature else a.key

    now = int(time.time())
    header = {"alg": "HS256", "typ": "JWT"}
    claims = {
        "sub": a.sub or f"dummy-{a.role}",
        "role": a.role,
        "iss": a.issuer,
        "aud": a.audience,
        "iat": now,
        "exp": now + a.ttl,
        "jti": uuid.uuid4().hex,
    }
    signing_input = f"{b64(json.dumps(header, separators=(',', ':')).encode())}.{b64(json.dumps(claims, separators=(',', ':')).encode())}"
    sig = hmac.new(key.encode(), signing_input.encode(), hashlib.sha256).digest()
    print(f"{signing_input}.{b64(sig)}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
