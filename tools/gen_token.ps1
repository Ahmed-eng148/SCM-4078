param(
  [ValidateSet('admin','user')][string]$Role = 'user',
  [int]$Ttl = 3600,
  [string]$Key = $env:Jwt__Key,
  [string]$Issuer = 'scm-4078-auth',
  [string]$Audience = 'scm-4078-api',
  [switch]$BadSignature
)
function B64([byte[]]$b) { [Convert]::ToBase64String($b).TrimEnd('=').Replace('+','-').Replace('/','_') }
$now = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
$h = B64 ([Text.Encoding]::UTF8.GetBytes('{"alg":"HS256","typ":"JWT"}'))
$claims = @{ sub="dummy-$Role"; role=$Role; iss=$Issuer; aud=$Audience; iat=$now; exp=($now+$Ttl); jti=[guid]::NewGuid().ToString('N') } | ConvertTo-Json -Compress
$p = B64 ([Text.Encoding]::UTF8.GetBytes($claims))
$k = if ($BadSignature) { "wrong-key-$Key" } else { $Key }
$hmac = [System.Security.Cryptography.HMACSHA256]::new([Text.Encoding]::UTF8.GetBytes($k))
$s = B64 ($hmac.ComputeHash([Text.Encoding]::UTF8.GetBytes("$h.$p")))
"$h.$p.$s"
