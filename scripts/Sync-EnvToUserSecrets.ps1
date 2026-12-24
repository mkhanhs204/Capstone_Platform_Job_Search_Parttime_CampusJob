<#
.SYNOPSIS
    Sync keys from root .env into dotnet user-secrets (for dotnet run / IDE)
    and optionally generate CampusJob_FrontEnd_Web/.env (for running Vite outside Docker).

.EXAMPLE
    .\scripts\Sync-EnvToUserSecrets.ps1
    .\scripts\Sync-EnvToUserSecrets.ps1 -SyncFrontendEnv
    .\scripts\Sync-EnvToUserSecrets.ps1 -DryRun
#>
[CmdletBinding()]
param(
    [string]$EnvFile = "",
    [string]$ApiProject = "",
    [switch]$SyncFrontendEnv,
    [switch]$IncludePlaceholders,
    [switch]$DryRun
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$scriptDir = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }
$repoRoot = Split-Path -Parent $scriptDir

if ([string]::IsNullOrWhiteSpace($EnvFile)) {
    $EnvFile = Join-Path $repoRoot ".env"
}
if ([string]::IsNullOrWhiteSpace($ApiProject)) {
    $ApiProject = Join-Path $repoRoot "CampusJob_Backend\src\CampusJob.API\CampusJob.API.csproj"
}

if (-not (Test-Path $EnvFile)) {
    throw "Env file not found: $EnvFile. Copy .env.example to .env and fill in your keys first."
}

if (-not (Test-Path $ApiProject)) {
    throw "API project not found: $ApiProject"
}

function Test-IsPlaceholder {
    param([string]$Value)
    if ([string]::IsNullOrWhiteSpace($Value)) { return $true }
    return ($Value -match '^(?i)your[-_]')
}

# Parse .env file
$envMap = @{}
$lines = [System.IO.File]::ReadAllLines($EnvFile, [System.Text.Encoding]::UTF8)
foreach ($rawLine in $lines) {
    $line = $rawLine.Trim()
    if ([string]::IsNullOrWhiteSpace($line) -or $line.StartsWith("#")) {
        continue
    }
    $eqIndex = $line.IndexOf("=")
    if ($eqIndex -lt 1) {
        continue
    }
    $key = $line.Substring(0, $eqIndex).Trim()
    $val = $line.Substring($eqIndex + 1).Trim()

    if ($val.Length -ge 2) {
        if (($val.StartsWith('"') -and $val.EndsWith('"')) -or ($val.StartsWith("'") -and $val.EndsWith("'"))) {
            $val = $val.Substring(1, $val.Length - 2)
        }
    }
    $envMap[$key] = $val
}

function Get-EnvVal {
    param([string]$Name, [string]$Default = "")
    if ($envMap.ContainsKey($Name) -and -not [string]::IsNullOrEmpty($envMap[$Name])) {
        return $envMap[$Name]
    }
    return $Default
}

# Direct mapping from .env variable -> dotnet user-secrets key
$directMapping = [ordered]@{
    "Jwt:SecretKey"         = "JWT_SECRET"
    "Jwt:Issuer"            = "JWT_ISSUER"
    "Jwt:Audience"          = "JWT_AUDIENCE"
    "Jwt:ExpiryMinutes"     = "JWT_EXPIRY_MINUTES"
    "PayOS:ClientId"        = "PAYOS_CLIENT_ID"
    "PayOS:ApiKey"          = "PAYOS_API_KEY"
    "PayOS:ChecksumKey"     = "PAYOS_CHECKSUM_KEY"
    "Gemini:ApiKey"         = "GEMINI_API_KEY"
    "Gemini:Model"          = "GEMINI_MODEL"
    "TrackAsia:ApiKey"      = "TRACKASIA_API_KEY"
    "Ekyc:HashSecretKey"    = "EKYC_HASH_SECRET_KEY"
    "Ekyc:EncryptionKey"    = "EKYC_ENCRYPTION_KEY"
    "Resend:ApiKey"         = "RESEND_API_KEY"
    "Resend:FromEmail"      = "RESEND_FROM_EMAIL"
    "Resend:FromName"       = "RESEND_FROM_NAME"
    "Smtp:Enabled"          = "SMTP_ENABLED"
    "Smtp:Host"             = "SMTP_HOST"
    "Smtp:Port"             = "SMTP_PORT"
    "Smtp:Username"         = "SMTP_USERNAME"
    "Smtp:Password"         = "SMTP_PASSWORD"
    "SpeedSms:AccessToken"  = "SPEEDSMS_ACCESS_TOKEN"
    "Cloudinary:CloudName"  = "CLOUDINARY_CLOUD_NAME"
    "Cloudinary:ApiKey"     = "CLOUDINARY_API_KEY"
    "Cloudinary:ApiSecret"  = "CLOUDINARY_API_SECRET"
    "GoogleAuth:ClientId"   = "GOOGLE_AUTH_CLIENT_ID"
    "Firebase:Enabled"      = "FIREBASE_ENABLED"
}

$secretsToSet = [ordered]@{}
$skippedPlaceholders = New-Object System.Collections.Generic.List[string]

foreach ($secretKey in $directMapping.Keys) {
    $envKey = $directMapping[$secretKey]
    $val = Get-EnvVal $envKey

    # Skip empty SMTP credentials quietly when SMTP is disabled
    if (($envKey -eq "SMTP_USERNAME" -or $envKey -eq "SMTP_PASSWORD") -and ((Get-EnvVal "SMTP_ENABLED" "false").ToLowerInvariant() -ne "true") -and [string]::IsNullOrWhiteSpace($val)) {
        continue
    }

    if ((Test-IsPlaceholder $val) -and (-not $IncludePlaceholders)) {
        $skippedPlaceholders.Add("$envKey -> $secretKey")
        continue
    }
    $secretsToSet[$secretKey] = $val
}

# ConnectionStrings for local dotnet run (auto-convert host.docker.internal -> localhost)
$dbPassword = Get-EnvVal "DB_PASSWORD"
if ((Test-IsPlaceholder $dbPassword) -and (-not $IncludePlaceholders)) {
    $skippedPlaceholders.Add("DB_PASSWORD -> ConnectionStrings:MyCnn & ConnectionStrings:DefaultConnection")
} else {
    $dbHost = Get-EnvVal "DB_HOST" "localhost"
    if ($dbHost -eq "host.docker.internal") { $dbHost = "localhost" }
    $dbPort = Get-EnvVal "DB_PORT" "3306"
    $dbName = Get-EnvVal "DB_NAME" "campusjob"
    $dbUser = Get-EnvVal "DB_USER" "root"
    $connStr = "Server=$dbHost;Port=$dbPort;Database=$dbName;Uid=$dbUser;Pwd=$dbPassword;Charset=utf8mb4;"
    $secretsToSet["ConnectionStrings:MyCnn"] = $connStr
    $secretsToSet["ConnectionStrings:DefaultConnection"] = $connStr
}

# Redis for local dotnet run (auto-convert redis:6379 -> 127.0.0.1:6379)
$redisConn = Get-EnvVal "REDIS_CONNECTION_STRING"
if (-not [string]::IsNullOrWhiteSpace($redisConn)) {
    $localRedis = $redisConn -replace '^redis:', '127.0.0.1:'
    $secretsToSet["Redis:ConnectionString"] = $localRedis
}
$redisInstance = Get-EnvVal "REDIS_INSTANCE_NAME"
if (-not [string]::IsNullOrWhiteSpace($redisInstance)) {
    $secretsToSet["Redis:InstanceName"] = $redisInstance
}

# Firebase CredentialsPath for local dotnet run (/app/.local/... -> .local/...)
$fbPath = Get-EnvVal "FIREBASE_CREDENTIALS_PATH"
if (-not [string]::IsNullOrWhiteSpace($fbPath)) {
    $localFbPath = $fbPath -replace '^/app/', ''
    $secretsToSet["Firebase:CredentialsPath"] = $localFbPath
}

Write-Host ""
Write-Host "=== Sync .env -> dotnet user-secrets ===" -ForegroundColor Cyan
Write-Host "Source .env : $EnvFile"
Write-Host "API Project : $ApiProject"

if ($secretsToSet.Count -gt 0) {
    Write-Host ""
    Write-Host "Keys to update in dotnet user-secrets ($($secretsToSet.Count)):" -ForegroundColor Green
    foreach ($k in $secretsToSet.Keys) {
        Write-Host "  + $k"
    }

    if (-not $DryRun) {
        $jsonPayload = $secretsToSet | ConvertTo-Json -Depth 3
        $jsonPayload | dotnet user-secrets set --project $ApiProject
        if ($LASTEXITCODE -ne 0) {
            throw "dotnet user-secrets set failed with exit code $LASTEXITCODE"
        }
        Write-Host ""
        Write-Host "Synced successfully to dotnet user-secrets." -ForegroundColor Green
    } else {
        Write-Host ""
        Write-Host "[DryRun] No changes written to user-secrets." -ForegroundColor Yellow
    }
} else {
    Write-Host ""
    Write-Host "No real keys found to sync (all secret values are still placeholders)." -ForegroundColor Yellow
}

if ($skippedPlaceholders.Count -gt 0) {
    Write-Host ""
    Write-Host "Skipped placeholder keys (not yet filled in .env, existing user-secrets preserved):" -ForegroundColor Yellow
    foreach ($item in $skippedPlaceholders) {
        Write-Host "  - $item"
    }
}

# Optionally sync CampusJob_FrontEnd_Web/.env for running npm run dev outside Docker
if ($SyncFrontendEnv) {
    $feEnvPath = Join-Path $repoRoot "CampusJob_FrontEnd_Web\.env"
    $apiPort = Get-EnvVal "API_PORT" "5042"
    $feTrackAsia = Get-EnvVal "VITE_TRACKASIA_API_KEY"
    if (Test-IsPlaceholder $feTrackAsia) {
        $beTrackAsia = Get-EnvVal "TRACKASIA_API_KEY"
        if (-not (Test-IsPlaceholder $beTrackAsia)) {
            $feTrackAsia = $beTrackAsia
        }
    }

    $feContent = @(
        "# Auto-generated by scripts/Sync-EnvToUserSecrets.ps1 (LOCAL ONLY - GITIGNORED)"
        "VITE_API_BASE_URL="
        "VITE_API_URL=http://127.0.0.1:$apiPort"
        "VITE_TRACKASIA_API_KEY=$feTrackAsia"
    ) -join "`r`n"

    if (-not $DryRun) {
        [System.IO.File]::WriteAllText($feEnvPath, $feContent + "`r`n", [System.Text.Encoding]::UTF8)
        Write-Host ""
        Write-Host "Synced Frontend local env: $feEnvPath" -ForegroundColor Green
    } else {
        Write-Host ""
        Write-Host "[DryRun] Would write Frontend local env: $feEnvPath" -ForegroundColor Yellow
    }
}
