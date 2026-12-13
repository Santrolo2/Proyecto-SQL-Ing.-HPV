# Ejecutar con PowerShell 7 (pwsh) despues de Instalar-Accesos.ps1.
# Cada prueba usa una transaccion que se revierte, incluso ante un error inesperado.
$ErrorActionPreference = 'Stop'

function Test-Operacion($Conexion, $Nombre, $SQL, [int[]]$ErroresEsperados = @()) {
    $tx = $Conexion.BeginTransaction()
    try {
        $comando = $Conexion.CreateCommand()
        $comando.Transaction = $tx
        $comando.CommandText = 'SELECT ORIGINAL_LOGIN()'
        $usuario = $comando.ExecuteScalar()
        $comando.CommandText = $SQL
        try {
            [void]$comando.ExecuteNonQuery()
        } catch [System.Data.SqlClient.SqlException] {
            $numero = $_.Exception.Number
            if ($numero -notin $ErroresEsperados) { throw }
            return [pscustomobject]@{ Cuenta = $usuario; Operacion = $Nombre; Resultado = 'Denegado'; ErrorSQL = $numero }
        }
        if ($ErroresEsperados.Count) { throw "Se esperaba una denegacion en: $Nombre" }
        [pscustomobject]@{ Cuenta = $usuario; Operacion = $Nombre; Resultado = 'Permitido'; ErrorSQL = $null }
    } finally {
        if ($tx.Connection) { $tx.Rollback() }
        $tx.Dispose()
    }
}

$carpeta = Join-Path $env:LOCALAPPDATA 'ANDISA\MSSQLLocalDB'
foreach ($perfil in 'mostrador','flota','auditoria') {
    $cuenta = "andisa_$perfil"
    $credencial = Import-Clixml -LiteralPath (Join-Path $carpeta "$cuenta.xml")
    $credencial.Password.MakeReadOnly()
    $login = [System.Data.SqlClient.SqlCredential]::new($cuenta, $credencial.Password)
    $cn = [System.Data.SqlClient.SqlConnection]::new('Server=(localdb)\MSSQLLocalDB;Database=ANDISA', $login)
    try {
        $cn.Open()
        $identidad = $cn.CreateCommand()
        $identidad.CommandText = "SELECT IIF(ORIGINAL_LOGIN() = @u AND USER_NAME() = @u AND IS_ROLEMEMBER(@r) = 1 AND IS_SRVROLEMEMBER('sysadmin') = 0 AND IS_ROLEMEMBER('db_owner') = 0, 1, 0)"
        [void]$identidad.Parameters.AddWithValue('@u', $cuenta)
        [void]$identidad.Parameters.AddWithValue('@r', "rol_$perfil")
        if ([int]$identidad.ExecuteScalar() -ne 1) { throw "Identidad o membresia inesperada para $cuenta." }
        switch ($perfil) {
            'mostrador' {
                Test-Operacion $cn 'Consultar clave y nombre del cliente' 'SELECT clave, nomcompleto FROM dbo.clientes'
                Test-Operacion $cn 'Leer el domicilio del cliente' 'SELECT domicilio FROM dbo.clientes' @(229,230)
                Test-Operacion $cn 'Registrar una renta por procedimiento' @'
SET NOCOUNT ON;
DECLARE @c int = (SELECT MIN(clave) FROM dbo.clientes);
DECLARE @e int = (SELECT MIN(clave) FROM dbo.empleados WHERE activo = 1);
DECLARE @v varchar(12), @s smallint;
SELECT TOP (1) @v = v.numeco, @s = v.numsuc
FROM dbo.vehiculos v JOIN dbo.vehiculo_estado es ON es.numeco = v.numeco
WHERE es.estatus = 'D' ORDER BY v.numeco;
IF @v IS NULL OR @c IS NULL OR @e IS NULL THROW 51002, 'Se requiere un vehiculo disponible, un cliente y un empleado activo.', 1;
DECLARE @inicio smalldatetime = GETDATE(), @fin smalldatetime = DATEADD(day, 1, GETDATE());
EXEC dbo.REGISTRAR_RENTA @c, @e, @s, @v, @inicio, @fin;
IF NOT EXISTS (SELECT 1 FROM dbo.vehiculo_estado WHERE numeco = @v AND estatus = 'R' AND saldo_pendiente > 0)
    THROW 51003, 'No se registro el efecto de la renta.', 1;
'@
                Test-Operacion $cn 'Insertar directamente un contrato' 'INSERT dbo.contratos_renta DEFAULT VALUES' @(229)
            }
            'flota' {
                Test-Operacion $cn 'Registrar y finalizar un mantenimiento una sola vez' @'
SET NOCOUNT ON;
DECLARE @v varchar(12) = (SELECT MIN(numeco) FROM dbo.vehiculos);
INSERT dbo.mantenimientos (numeco, descripcion) VALUES (@v, 'Prueba de permisos');
DECLARE @id int = SCOPE_IDENTITY();
UPDATE dbo.mantenimientos SET costo = 125.50, fechafin = GETDATE() WHERE idmanto = @id AND fechafin IS NULL;
IF NOT EXISTS (SELECT 1 FROM dbo.mantenimientos WHERE idmanto = @id AND costo = 125.50 AND fechafin IS NOT NULL)
    THROW 51004, 'No se registro el cierre del mantenimiento.', 1;
UPDATE dbo.mantenimientos SET costo = 0 WHERE idmanto = @id AND fechafin IS NULL;
IF @@ROWCOUNT <> 0 THROW 51005, 'El folio se cerro dos veces.', 1;
'@
                Test-Operacion $cn 'Eliminar un mantenimiento' 'DELETE FROM dbo.mantenimientos WHERE 1=0' @(229)
                Test-Operacion $cn 'Consultar la tabla de clientes' 'SELECT clave FROM dbo.clientes' @(229)
            }
            'auditoria' {
                Test-Operacion $cn 'Consultar la vista de contratos' 'SELECT * FROM dbo.vcontratos'
                Test-Operacion $cn 'Consultar los movimientos por contrato' 'SELECT * FROM dbo.REPOMOVCONTRATO(1)'
                Test-Operacion $cn 'Leer la bitacora' 'SELECT * FROM dbo.auditoria_cambios'
                Test-Operacion $cn 'Modificar la bitacora' 'UPDATE dbo.auditoria_cambios SET accion = accion WHERE 1=0' @(229)
                Test-Operacion $cn 'Ejecutar el procedimiento de renta' 'EXEC dbo.REGISTRAR_RENTA 1,1,101,''ECO-01'',''20261211'',''20261212''' @(229)
            }
        }
    } finally {
        $cn.Dispose()
    }
}
