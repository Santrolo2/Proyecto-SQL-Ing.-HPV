using System.Data;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

// Ejecutar desde la raíz del proyecto con
// dotnet run --project Unidad_IV/VerificarConcurrencia
// Crea y elimina una base de pruebas con el esquema real de ANDISA.
var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
var database = "Practica_U4_" + Guid.NewGuid().ToString("N");
SqlConnection Open(string db)
{
    var builder = new SqlConnectionStringBuilder
    {
        DataSource = @"(localdb)\MSSQLLocalDB",
        InitialCatalog = db,
        IntegratedSecurity = true,
        TrustServerCertificate = true,
        Pooling = false,
        ConnectTimeout = 45
    };
    var connection = new SqlConnection(builder.ConnectionString);
    connection.Open();
    Execute(connection, "SET NOCOUNT ON; SET DATEFORMAT ymd; SET LOCK_TIMEOUT 12000;");
    return connection;
}
static void Execute(SqlConnection connection, string sql)
{
    using var command = new SqlCommand(sql, connection) { CommandTimeout = 25 };
    command.ExecuteNonQuery();
}
static object Scalar(SqlConnection connection, string sql)
{
    using var command = new SqlCommand(sql, connection) { CommandTimeout = 25 };
    return command.ExecuteScalar() ?? throw new Exception("La consulta no devolvió un resultado.");
}
static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}
void Setup(SqlConnection connection)
{
    foreach (var name in new[] { "tablas", "triggers", "vistas", "procedural", "inserts" })
    {
        var sql = File.ReadAllText(Path.Combine(root, $"ANDISA_{name}.sql"));
        if (name == "tablas") sql = sql[sql.IndexOf("CREATE TABLE clientes", StringComparison.Ordinal)..];
        foreach (var batch in Regex.Split(sql, @"(?im)^\s*GO\s*$"))
            if (!string.IsNullOrWhiteSpace(batch)) Execute(connection, batch);
    }
}
static void Rent(SqlConnection connection, string vehicle, int payment)
{
    using var command = new SqlCommand(
        "EXEC dbo.REGISTRAR_RENTA 1, 1, 101, @vehicle, '20261211', '20261213', @payment", connection)
    { CommandTimeout = 25 };
    command.Parameters.Add("@vehicle", SqlDbType.VarChar, 10).Value = vehicle;
    command.Parameters.Add("@payment", SqlDbType.Int).Value = payment;
    command.ExecuteNonQuery();
}
static void CheckState(SqlConnection connection, string vehicle, string status, int balance, int contracts, int movements, int audit)
{
    using var command = new SqlCommand("""
        SELECT e.estatus,e.saldo_pendiente,
            (SELECT COUNT(*) FROM dbo.contratos_renta c WHERE c.numeco=e.numeco),
            (SELECT COUNT(*) FROM dbo.movimientos_renta m JOIN dbo.contratos_renta c
             ON c.numcontrato=m.numcontrato WHERE c.numeco=e.numeco),
            (SELECT COUNT(*) FROM dbo.auditoria_cambios WHERE referencia LIKE '% Eco '+e.numeco)
        FROM dbo.vehiculo_estado e WHERE e.numeco=@vehicle
        """, connection);
    command.Parameters.Add("@vehicle", SqlDbType.VarChar, 10).Value = vehicle;
    using var row = command.ExecuteReader();
    Check(row.Read(), $"No existe {vehicle}.");
    var actual = (row.GetString(0).Trim(), Convert.ToInt32(row.GetDecimal(1)), row.GetInt32(2), row.GetInt32(3), row.GetInt32(4));
    Check(actual == (status, balance, contracts, movements, audit), $"{vehicle} inesperado: {actual}");
    Console.WriteLine($"  {vehicle}: {status}, saldo {balance}, contratos {contracts}, movimientos {movements}, auditoría {audit}");
}
static async Task<string> WaitForBlockAsync(SqlConnection observer, int waitingSession)
{
    for (var attempt = 0; attempt < 120; attempt++)
    {
        using var command = new SqlCommand("""
            SELECT wait_type FROM sys.dm_exec_requests
            WHERE session_id=@session AND blocking_session_id=@@SPID
              AND wait_type LIKE 'LCK[_]M[_]%'
            """, observer);
        command.Parameters.Add("@session", SqlDbType.Int).Value = waitingSession;
        if (command.ExecuteScalar() is string wait) return wait;
        await Task.Delay(50);
    }
    throw new TimeoutException("No se observó el bloqueo de la segunda sesión.");
}
static void RollbackIfOpen(SqlConnection connection) => Execute(connection, "IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;");
try
{
    using (var master = Open("master")) Execute(master, $"CREATE DATABASE [{database}]");
    using (var setup = Open(database)) Setup(setup);
    using var a = Open(database);
    using var b = Open(database);
    Console.WriteLine("ANDISA: prueba de concurrencia en una copia temporal");
    try
    {
        Rent(a, "ECO-01", 1101);
        throw new Exception("Se aceptó un pago mayor que el cargo.");
    }
    catch (SqlException error) when (error.Message.Contains("ck_vehiculo_estado_saldo"))
    {
        Console.WriteLine("  Pago excesivo rechazado y revertido.");
    }
    Check(Convert.ToInt32(Scalar(a, "SELECT @@TRANCOUNT")) == 0, "Quedó una transacción abierta.");
    CheckState(b, "ECO-01", "D", 0, 0, 0, 0);

    foreach (var (vehicle, closing, balance) in new[] { ("ECO-01", "COMMIT", 850), ("ECO-02", "ROLLBACK", 1400) })
    {
        Execute(a, "BEGIN TRANSACTION");
        try
        {
            Rent(a, vehicle, 250);
            var bSession = Convert.ToInt32(Scalar(b, "SELECT @@SPID"));
            var pending = Task.Run(() => Rent(b, vehicle, 100));
            var wait = await WaitForBlockAsync(a, bSession);
            Console.WriteLine($"  Sesión B espera por {vehicle}: {wait}");
            Execute(a, closing);
            try
            {
                await pending;
                Check(closing == "ROLLBACK", "La segunda renta se aceptó después del COMMIT.");
                Console.WriteLine("  A revirtió y B completó la renta.");
            }
            catch (SqlException error) when (closing == "COMMIT" && error.Message.Contains("NO ESTA DISPONIBLE"))
            {
                Console.WriteLine("  A confirmó y B recibió el rechazo esperado.");
            }
            CheckState(b, vehicle, "R", balance, 1, 2, 1);
        }
        finally { RollbackIfOpen(a); }
    }
    Execute(a, "BEGIN TRANSACTION");
    try
    {
        Execute(a, "UPDATE dbo.vehiculo_estado SET estatus='M' WHERE numeco='ECO-03'");
        try
        {
            Rent(a, "ECO-01", 0);
            throw new Exception("Se aceptó rentar de nuevo ECO-01.");
        }
        catch (SqlException error) when (error.Message.Contains("NO ESTA DISPONIBLE")) { }
        Check(Convert.ToInt32(Scalar(a, "SELECT XACT_STATE()")) == 1, "La transacción externa quedó inválida.");
        CheckState(a, "ECO-03", "M", 0, 0, 0, 0);
    }
    finally { RollbackIfOpen(a); }
    CheckState(b, "ECO-03", "D", 0, 0, 0, 0);
    Console.WriteLine("Todas las comprobaciones pasaron.");
}
finally
{
    using var master = Open("master");
    Execute(master, $"DROP DATABASE IF EXISTS [{database}]");
}
