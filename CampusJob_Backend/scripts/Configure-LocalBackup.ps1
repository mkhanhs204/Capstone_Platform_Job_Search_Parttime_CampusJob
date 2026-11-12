#requires -Version 7.0
[CmdletBinding()]
param(
    [string]$MySqlDumpPath = (Join-Path $env:ProgramFiles 'MySQL\MySQL Server 8.0\bin\mysqldump.exe')
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if (!$IsWindows) { throw 'This local setup script requires Windows and PowerShell 7.' }

$backendRoot = [IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot))
$apiRoot = Join-Path $backendRoot 'src\CampusJob.API'
$assemblyPath = Join-Path $apiRoot 'bin\Debug\net8.0\MySqlConnector.dll'
if (!(Test-Path -LiteralPath $assemblyPath -PathType Leaf)) {
    throw 'Build CampusJob.API in Debug before configuring local backup.'
}
if (![IO.Path]::IsPathFullyQualified($MySqlDumpPath) -or
    !(Test-Path -LiteralPath $MySqlDumpPath -PathType Leaf)) {
    throw 'MySqlDumpPath must point to the installed mysqldump.exe.'
}

# Match the API's configuration precedence; never print connection strings or credentials.
$project = [xml](Get-Content -LiteralPath (Join-Path $apiRoot 'CampusJob.API.csproj') -Raw)
$secretsId = [string]($project.Project.PropertyGroup.UserSecretsId | Where-Object { $_ } | Select-Object -First 1)
$secretsPath = Join-Path ([Environment]::GetFolderPath('ApplicationData')) ('Microsoft\UserSecrets\' + $secretsId + '\secrets.json')
$developmentPath = Join-Path $apiRoot 'appsettings.Development.json'
$localSettingsPath = Join-Path $apiRoot 'appsettings.Backup.local.json'
$connections = @{}
foreach ($configPath in @((Join-Path $apiRoot 'appsettings.json'), $developmentPath, $localSettingsPath, $secretsPath)) {
    if (!(Test-Path -LiteralPath $configPath -PathType Leaf)) { continue }
    try { $configuration = Get-Content -LiteralPath $configPath -Raw | ConvertFrom-Json }
    catch { throw 'Could not parse an API configuration file. No credentials were displayed.' }
    $nested = $configuration.PSObject.Properties['ConnectionStrings']
    foreach ($key in @('MyCnn', 'DefaultConnection')) {
        if ($null -ne $nested) {
            $value = $nested.Value.PSObject.Properties[$key]
            if ($null -ne $value) { $connections[$key] = [string]$value.Value }
        }
        $flat = $configuration.PSObject.Properties['ConnectionStrings:' + $key]
        if ($null -ne $flat) { $connections[$key] = [string]$flat.Value }
    }
}
foreach ($key in @('MyCnn', 'DefaultConnection')) {
    $value = [Environment]::GetEnvironmentVariable('ConnectionStrings__' + $key)
    if ($null -ne $value) { $connections[$key] = $value }
}
$connectionString = $connections['MyCnn']
if ([string]::IsNullOrWhiteSpace($connectionString)) { $connectionString = $connections['DefaultConnection'] }
if ([string]::IsNullOrWhiteSpace($connectionString)) { throw 'The API database connection is not configured.' }
Add-Type -Path $assemblyPath
try { $connection = [MySqlConnector.MySqlConnectionStringBuilder]::new($connectionString) }
catch { throw 'The API database connection could not be parsed. No credentials were displayed.' }
if ($connection.Server -notin @('localhost', '127.0.0.1', '::1')) {
    throw 'Local setup only accepts localhost, 127.0.0.1 or ::1. Configure other environments explicitly.'
}
if ($connection.Database -notmatch '\A[A-Za-z0-9_]{1,64}\z') { throw 'The database name is invalid for backup.' }
if ([string]::IsNullOrWhiteSpace($connection.UserID)) { throw 'A MySQL user is required.' }
if ($connection.CertificateFile -or $connection.SslCert -or $connection.SslKey) {
    throw 'Client certificate authentication requires a manually configured MySQL option file.'
}

function Protect-BackupPath([string]$Path, [bool]$IsDirectory) {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent().User
    $system = [Security.Principal.SecurityIdentifier]::new('S-1-5-18')
    if ($IsDirectory) {
        $security = [Security.AccessControl.DirectorySecurity]::new()
        $inheritance = [Security.AccessControl.InheritanceFlags]'ContainerInherit,ObjectInherit'
    } else {
        $security = [Security.AccessControl.FileSecurity]::new()
        $inheritance = [Security.AccessControl.InheritanceFlags]::None
    }
    $security.SetAccessRuleProtection($true, $false)
    foreach ($account in @($identity, $system)) {
        $security.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new(
            $account, [Security.AccessControl.FileSystemRights]::FullControl,
            $inheritance, [Security.AccessControl.PropagationFlags]::None,
            [Security.AccessControl.AccessControlType]::Allow))
    }
    # Persist only the DACL; Set-Acl can also request SeSecurityPrivilege for the SACL.
    if ($IsDirectory) {
        [IO.FileSystemAclExtensions]::SetAccessControl([IO.DirectoryInfo]::new($Path), $security)
    } else {
        [IO.FileSystemAclExtensions]::SetAccessControl([IO.FileInfo]::new($Path), $security)
    }
}

$localRoot = Join-Path $backendRoot '.local'
$credentialsDirectory = Join-Path $localRoot 'backup-runtime'
$storageDirectory = Join-Path $localRoot 'backups'
foreach ($directory in @($localRoot, $credentialsDirectory, $storageDirectory)) {
    if (Test-Path -LiteralPath $directory) {
        if ((Get-Item -LiteralPath $directory).Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw 'Local backup paths must not be symlinks or junctions.'
        }
    } else {
        [void][IO.Directory]::CreateDirectory($directory)
    }
}
Protect-BackupPath $credentialsDirectory $true
Protect-BackupPath $storageDirectory $true
$credentialsPath = Join-Path $credentialsDirectory 'mysql.cnf'
if (Test-Path -LiteralPath $credentialsPath) {
    if ((Get-Item -LiteralPath $credentialsPath).Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw 'The credentials file must not be a symlink.'
    }
    Protect-BackupPath $credentialsPath $false
}

function Quote-MySqlOption([string]$Value) {
    '"' + $Value.Replace('\', '\\').Replace('"', '\"').Replace([string][char]13, '\r').Replace([string][char]10, '\n').Replace([string][char]9, '\t') + '"'
}
$sslMode = switch ($connection.SslMode.ToString()) {
    'Disabled' { 'DISABLED' }
    'Preferred' { 'PREFERRED' }
    'Required' { 'REQUIRED' }
    'VerifyCA' { 'VERIFY_CA' }
    'VerifyFull' { 'VERIFY_IDENTITY' }
    default { throw 'Unsupported MySQL SSL mode.' }
}
$optionLines = @(
    '[client]', ('host=' + (Quote-MySqlOption $connection.Server)),
    ('port=' + $connection.Port), 'protocol=TCP',
    ('user=' + (Quote-MySqlOption $connection.UserID)),
    ('password=' + (Quote-MySqlOption $connection.Password)), ('ssl-mode=' + $sslMode)
)
if ($connection.SslCa) { $optionLines += 'ssl-ca=' + (Quote-MySqlOption $connection.SslCa) }
$lineFeed = [string][char]10
[IO.File]::WriteAllText($credentialsPath, ($optionLines -join $lineFeed) + $lineFeed, [Text.UTF8Encoding]::new($false))

$backup = [ordered]@{
    Enabled = $true
    MySqlDumpPath = 'mysqldump'
    CredentialsFile = '.local/backup-runtime/mysql.cnf'
    DatabaseName = $connection.Database
    StorageDirectory = '.local/backups'
    TimeoutMinutes = 20
    LeaseMinutes = 30
    AutomaticEnabled = $false
    DailyHourVietnam = 2
}
$restore = [ordered]@{
    Enabled = $true
    MySqlClientPath = 'mysql'
    CredentialsFile = '.local/backup-runtime/mysql.cnf'
    BackupDirectory = '.local/backups'
    TimeoutMinutes = 60
}
[IO.File]::WriteAllText($localSettingsPath, (@{ Backup = $backup; Restore = $restore } | ConvertTo-Json -Depth 8) + [Environment]::NewLine, [Text.UTF8Encoding]::new($false))
Write-Output ('Configured manual backup for local database: ' + $connection.Database)
Write-Output ('Backup files: ' + $storageDirectory)
Write-Output 'Credentials are private to the current Windows user and SYSTEM, and ignored by git.'
Write-Output 'Automatic backups remain disabled. Restart the API in Development to apply.'
