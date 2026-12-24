# Chép các key dịch vụ từ .env local lên /opt/campusjob/.env trên máy chủ.
# Chỉ điền dòng đang trống và không in giá trị nào ra màn hình.
param(
    [Parameter(Mandatory)] [string]$Server,
    [string]$KeyFile = "$env:USERPROFILE\.ssh\campusjob.pem",
    [string]$EnvFile
)
$ErrorActionPreference = 'Stop'
# PowerShell 5.1 chưa có $PSScriptRoot khi tính giá trị mặc định của param
if (-not $EnvFile) { $EnvFile = Join-Path $PSScriptRoot '..\.env' }

$names = 'RESEND_API_KEY', 'CLOUDINARY_CLOUD_NAME', 'CLOUDINARY_API_KEY', 'CLOUDINARY_API_SECRET',
         'TRACKASIA_API_KEY', 'GEMINI_API_KEY'
$pairs = @()
foreach ($line in Get-Content $EnvFile) {
    if ($line -notmatch '^([A-Z_]+)=(.*)$' -or $names -notcontains $Matches[1]) { continue }
    $name = $Matches[1]; $value = $Matches[2].Trim().Trim('"', "'")
    if (-not $value -or $value -match '^(your[-_]|change[-_]?me|placeholder)') { Write-Host "Bỏ qua ${name}: local chưa có giá trị thật"; continue }
    $pairs += "$name=$value"
}

$email = Read-Host 'Email nhận cảnh báo chứng chỉ HTTPS (Enter để bỏ qua)'
if ($email) { $pairs += "ACME_EMAIL=$($email.Trim())" }

$remote = @'
import os, re, sys
path = "/opt/campusjob/.env"
new = dict(l.split("=", 1) for l in sys.stdin.read().replace("\r", "").split("\n") if "=" in l)
lines = open(path).read().split("\n")
for i, line in enumerate(lines):
    m = re.match(r"([A-Z_]+)=(.*)$", line)
    if m and m[1] in new:
        if m[2].strip():
            print("giu nguyen", m[1])
        else:
            lines[i] = m[1] + "=" + new[m[1]]
            print("da dien   ", m[1])
fd = os.open(path + ".tmp", os.O_WRONLY | os.O_CREAT | os.O_TRUNC, 0o600)
with os.fdopen(fd, "w") as f:
    f.write("\n".join(lines))
os.replace(path + ".tmp", path)
'@
$code = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($remote))
$pairs | ssh -i $KeyFile "ubuntu@$Server" "echo $code | base64 -d > /tmp/push-env.py; python3 /tmp/push-env.py; rm -f /tmp/push-env.py"
if ($LASTEXITCODE -ne 0) { throw 'Không chép được lên máy chủ.' }
