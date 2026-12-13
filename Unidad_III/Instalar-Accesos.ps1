# Ejecutar con PowerShell 7 (pwsh) en la computadora que hospeda la LocalDB.
# Las credenciales se cifran con DPAPI para el usuario actual de Windows.
# -Demo reproduce las claves públicas del ejercicio en la instancia local.
param([switch]$Demo)
$ErrorActionPreference = 'Stop'
$carpeta = Join-Path $env:LOCALAPPDATA 'ANDISA\MSSQLLocalDB'
$cuentas = 'andisa_mostrador', 'andisa_flota', 'andisa_auditoria'
$clavesDemo = @{
    andisa_mostrador = 'Demo#2026_1'
    andisa_flota = 'Demo#2026_2'
    andisa_auditoria = 'Demo#2026_3'
}
$pendientes = @{}
$conexion = [System.Data.SqlClient.SqlConnection]::new(
    'Server=(localdb)\MSSQLLocalDB;Database=ANDISA;Integrated Security=True')
$aleatorio = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$transaccion = $null
try {
    $conexion.Open()
    $transaccion = $conexion.BeginTransaction()
    $cmd = $conexion.CreateCommand()
    $cmd.Transaction = $transaccion
    [void][IO.Directory]::CreateDirectory($carpeta)
    foreach ($nombre in $cuentas) {
        $ruta = Join-Path $carpeta "$nombre.xml"
        $cmd.Parameters.Clear()
        [void]$cmd.Parameters.Add('@nombre', [System.Data.SqlDbType]::NVarChar, 128)
        $cmd.Parameters['@nombre'].Value = $nombre
        $cmd.CommandText = 'SELECT COUNT(*) FROM sys.server_principals WHERE name = @nombre'
        $existe = [int]$cmd.ExecuteScalar() -gt 0
        if ($Demo) {
            $secreto = ConvertTo-SecureString $clavesDemo[$nombre] -AsPlainText -Force
            $credencial = [PSCredential]::new($nombre, $secreto)
            $pendientes[$ruta] = $credencial
        } elseif (Test-Path -LiteralPath $ruta) {
            $credencial = Import-Clixml -LiteralPath $ruta
            if ($credencial.UserName -ne $nombre) { throw "Credencial incorrecta para $nombre." }
        } elseif ($existe) {
            throw "El login $nombre ya existe sin una credencial local asociada."
        } else {
            $bytes = New-Object byte[] 24
            $aleatorio.GetBytes($bytes)
            $secreto = ConvertTo-SecureString ('Az7!' + [Convert]::ToBase64String($bytes)) -AsPlainText -Force
            $credencial = [PSCredential]::new($nombre, $secreto)
            $credencial | Export-Clixml -LiteralPath $ruta -NoClobber
        }
        [void]$cmd.Parameters.Add('@clave', [System.Data.SqlDbType]::NVarChar, 128)
        $cmd.Parameters['@clave'].Value = $credencial.GetNetworkCredential().Password
        if ($existe) {
            $cmd.CommandText = @'
SELECT COUNT(*) FROM sys.sql_logins
WHERE name = @nombre AND is_disabled = 0 AND PWDCOMPARE(@clave, password_hash) = 1;
'@
            if ([int]$cmd.ExecuteScalar() -ne 1) {
                if (!$Demo -or !(Test-Path -LiteralPath $ruta)) { throw "El login $nombre no coincide con su credencial local." }
                $anterior = Import-Clixml -LiteralPath $ruta
                if ($anterior.UserName -ne $nombre) { throw "Credencial incorrecta para $nombre." }
                [void]$cmd.Parameters.Add('@anterior', [System.Data.SqlDbType]::NVarChar, 128)
                $cmd.Parameters['@anterior'].Value = $anterior.GetNetworkCredential().Password
                $cmd.CommandText = @'
IF NOT EXISTS (SELECT 1 FROM sys.sql_logins WHERE name = @nombre AND is_disabled = 0
    AND PWDCOMPARE(@anterior, password_hash) = 1 AND IS_SRVROLEMEMBER('sysadmin', @nombre) = 0)
    THROW 51005, 'La cuenta no pertenece a esta instalación de práctica.', 1;
DECLARE @ddl nvarchar(max) = N'ALTER LOGIN ' + QUOTENAME(@nombre)
    + N' WITH PASSWORD = ' + QUOTENAME(@clave, '''');
EXEC (@ddl);
'@
                [void]$cmd.ExecuteNonQuery()
            }
        } else {
            $cmd.CommandText = @'
DECLARE @ddl nvarchar(max) = N'CREATE LOGIN ' + QUOTENAME(@nombre)
    + N' WITH PASSWORD = ' + QUOTENAME(@clave, '''')
    + N', DEFAULT_DATABASE = [ANDISA], CHECK_POLICY = ON;';
EXEC (@ddl);
'@
            [void]$cmd.ExecuteNonQuery()
        }
    }
    $cmd.Parameters.Clear()
    $cmd.CommandText = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'ANDISA_accesos.sql'))
    [void]$cmd.ExecuteNonQuery()
    $transaccion.Commit()
    foreach ($ruta in $pendientes.Keys) {
        $pendientes[$ruta] | Export-Clixml -LiteralPath $ruta
    }
    Write-Output "Accesos aplicados en ANDISA. Credenciales locales cifradas en $carpeta"
} catch {
    if ($transaccion -and $transaccion.Connection) { $transaccion.Rollback() }
    throw
} finally {
    $conexion.Dispose()
    $aleatorio.Dispose()
}
