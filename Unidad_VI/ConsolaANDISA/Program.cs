using System.Data;
using System.Data.Common;
using System.Data.Odbc;
using System.Data.OleDb;
using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

// Unidad VI. Una interfaz de consola para ANDISA con tres tecnologías de conexión.
// Ejecutar: dotnet run --project Unidad_VI/ConsolaANDISA
// Comprobaciones: dotnet run --project Unidad_VI/ConsolaANDISA -- --verificar

var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
var mode = args.FirstOrDefault() ?? "";

if (mode == "--verificar")
{
    await VerifyPriorUnits();
    return;
}
if (mode == "--probar")
{
    await ProbeConnections();
    return;
}
if (mode is "--ayuda" or "--help")
{
    Console.WriteLine("Uso: dotnet run --project Unidad_VI/ConsolaANDISA [--probar|--verificar]");
    return;
}

Console.WriteLine("ANDISA | Unidad VI | Conectividad de bases de datos");
Console.WriteLine("Elija ODBC, OLE DB o el componente nativo de SQL Server.");
Console.Write("Tecnología [1 ODBC, 2 OLE DB, 3 SQL Server]: ");
var choice = Console.ReadLine()?.Trim();
if (choice is not ("1" or "2" or "3"))
{
    Console.WriteLine("Opción desconocida.");
    return;
}
Console.Write("Servidor o DSN=nombre [predeterminado (localdb)]: ");
var host = Console.ReadLine()?.Trim() ?? "";
if (host.Length == 0) host = "(localdb)";
Console.Write("Instancia [predeterminado MSSQLLocalDB si se usa LocalDB]: ");
var instance = Console.ReadLine()?.Trim() ?? "";
if (host.Equals("(localdb)", StringComparison.OrdinalIgnoreCase) && instance.Length == 0)
    instance = "MSSQLLocalDB";
Console.Write("Base de datos [ANDISA]: ");
var database = Console.ReadLine()?.Trim() ?? "";
if (database.Length == 0) database = "ANDISA";
Console.Write("Usuario SQL [vacío para autenticación de Windows]: ");
var user = Console.ReadLine()?.Trim() ?? "";
Console.Write("Contraseña: ");
var password = ReadPassword();
Console.WriteLine();
var dsn = choice == "1" && host.StartsWith("DSN=", StringComparison.OrdinalIgnoreCase);
var provider = "";
if (choice == "2")
{
    var defaultProvider = host.Equals("(localdb)", StringComparison.OrdinalIgnoreCase) ? "SQLOLEDB" : "MSOLEDBSQL";
    Console.Write($"Proveedor OLE DB [{defaultProvider}]: ");
    provider = Console.ReadLine()?.Trim() ?? "";
    if (provider.Length == 0) provider = defaultProvider;
}

try
{
    using var connection = Open(choice, host, instance, database, user, password, provider, dsn);
    Console.WriteLine($"Conectado a {connection.Database} mediante {Technology(choice)}.");
    while (true)
    {
        Console.WriteLine("\n1. SELECT de vehículos");
        Console.WriteLine("2. INSERT de mantenimiento");
        Console.WriteLine("3. Comprobar prácticas locales de las unidades III, IV y V");
        Console.WriteLine("0. Salir");
        Console.Write("Seleccione una opción: ");
        switch (Console.ReadLine()?.Trim())
        {
            case "1":
                try { ShowVehicles(connection, choice); }
                catch (Exception error) { Console.WriteLine("Error original: " + error.Message); }
                break;
            case "2":
                try { AddMaintenance(connection, choice); }
                catch (Exception error) { Console.WriteLine("Error original: " + error.Message); }
                break;
            case "3":
                await VerifyPriorUnits();
                break;
            case "0":
                return;
            default:
                Console.WriteLine("Opción desconocida.");
                break;
        }
    }
}
catch (Exception error)
{
    Console.WriteLine("Error original de conexión o consulta: " + error.Message);
    Environment.ExitCode = 1;
}

static string Technology(string choice) => choice switch
{
    "1" => "ODBC", "2" => "OLE DB", _ => "SQL Server nativo"
};

static string ReadPassword()
{
    if (Console.IsInputRedirected) return Console.ReadLine() ?? "";
    var characters = new List<char>();
    while (true)
    {
        var key = Console.ReadKey(intercept: true);
        if (key.Key == ConsoleKey.Enter) break;
        if (key.Key == ConsoleKey.Backspace)
        {
            if (characters.Count > 0) characters.RemoveAt(characters.Count - 1);
        }
        else if (!char.IsControl(key.KeyChar)) characters.Add(key.KeyChar);
    }
    return new string(characters.ToArray());
}

static DbConnection Open(string choice, string host, string instance, string database,
                         string user, string password, string provider, bool dsn)
{
    var server = instance.Length == 0 ? host : host + "\\" + instance;
    if (choice == "2" && provider.Equals("SQLOLEDB", StringComparison.OrdinalIgnoreCase)
        && host.Equals("(localdb)", StringComparison.OrdinalIgnoreCase))
    {
        var pipe = LocalDbPipe();
        if (pipe.Length > 0) server = pipe;
    }
    DbConnection connection;
    if (choice == "1")
    {
        var builder = new OdbcConnectionStringBuilder();
        if (dsn) builder["DSN"] = host[4..];
        else
        {
            builder.Driver = "ODBC Driver 17 for SQL Server";
            builder["Server"] = server;
        }
        builder["Database"] = database;
        if (user.Length == 0) builder["Trusted_Connection"] = "Yes";
        else { builder["UID"] = user; builder["PWD"] = password; }
        connection = new OdbcConnection(builder.ConnectionString);
    }
    else if (choice == "2")
    {
        var builder = new OleDbConnectionStringBuilder
        {
            Provider = provider,
            DataSource = server
        };
        builder["Initial Catalog"] = database;
        if (user.Length == 0) builder["Integrated Security"] = "SSPI";
        else { builder["User ID"] = user; builder["Password"] = password; }
        connection = new OleDbConnection(builder.ConnectionString);
    }
    else
    {
        var builder = new SqlConnectionStringBuilder
        {
            DataSource = server,
            InitialCatalog = database,
            IntegratedSecurity = user.Length == 0,
            TrustServerCertificate = true,
            ConnectTimeout = 15
        };
        if (user.Length > 0) { builder.UserID = user; builder.Password = password; }
        connection = new SqlConnection(builder.ConnectionString);
    }
    connection.Open();
    return connection;
}

static DbCommand Command(DbConnection connection, string sql, string choice, params object[] parameters)
{
    var command = connection.CreateCommand();
    command.CommandText = sql;
    command.CommandTimeout = 20;
    for (var i = 0; i < parameters.Length; i++)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = choice == "3" ? $"@p{i}" : $"p{i}";
        parameter.Value = parameters[i];
        command.Parameters.Add(parameter);
    }
    return command;
}

static void ShowVehicles(DbConnection connection, string choice)
{
    using var command = Command(connection, """
        SELECT v.numeco,v.marca,v.modelo,e.estatus,c.tarifa_dia
        FROM dbo.vehiculos v
        JOIN dbo.vehiculo_estado e ON e.numeco=v.numeco
        JOIN dbo.categorias_vehiculo c ON c.idcat=v.idcat
        ORDER BY v.numeco
        """, choice);
    using var reader = command.ExecuteReader();
    Console.WriteLine("Unidad    Marca       Modelo       Estado        Tarifa/día");
    var count = 0;
    while (reader.Read())
    {
        Console.WriteLine($"{reader.GetString(0),-9} {reader.GetString(1),-11} {reader.GetString(2),-12} {reader.GetString(3),-13} {reader.GetDecimal(4),10:C}");
        count++;
    }
    Console.WriteLine($"SELECT completado. {count} vehículos.");
}

static void TestInsertWithRollback(DbConnection connection, string choice)
{
    using var transaction = connection.BeginTransaction();
    try
    {
        var sql = choice == "3"
            ? "INSERT dbo.mantenimientos(numeco,descripcion) VALUES(@p0,@p1)"
            : "INSERT dbo.mantenimientos(numeco,descripcion) VALUES(?,?)";
        using var command = Command(connection, sql, choice, "ECO-01", "Prueba Unidad VI");
        command.Transaction = transaction;
        if (command.ExecuteNonQuery() != 1) throw new Exception("No se insertó el mantenimiento.");
        Console.WriteLine("INSERT comprobado dentro de una transacción de prueba.");
    }
    finally
    {
        transaction.Rollback();
        Console.WriteLine("Prueba revertida.");
    }
}

static void AddMaintenance(DbConnection connection, string choice)
{
    Console.Write("Número económico: ");
    var vehicle = Console.ReadLine()?.Trim() ?? "";
    Console.Write("Descripción del mantenimiento: ");
    var description = Console.ReadLine()?.Trim() ?? "";
    if (vehicle.Length == 0 || description.Length == 0)
    {
        Console.WriteLine("Los dos valores son obligatorios.");
        return;
    }
    Console.Write($"Confirmar INSERT para {vehicle} [s/N]: ");
    if (!string.Equals(Console.ReadLine()?.Trim(), "s", StringComparison.OrdinalIgnoreCase)) return;
    var sql = choice == "3"
        ? "INSERT dbo.mantenimientos(numeco,descripcion) VALUES(@p0,@p1)"
        : "INSERT dbo.mantenimientos(numeco,descripcion) VALUES(?,?)";
    using var command = Command(connection, sql, choice, vehicle, description);
    var affected = command.ExecuteNonQuery();
    Console.WriteLine($"INSERT completado. {affected} registro(s) insertado(s).");
}

async Task VerifyPriorUnits()
{
    var failures = 0;
    using (var connection = Open("3", "(localdb)", "MSSQLLocalDB", "ANDISA", "", "", "", false))
    {
        Console.WriteLine("Unidad III | Objetos y control de acceso");
        using var command = Command(connection, """
            SELECT (SELECT COUNT(*) FROM sys.database_principals WHERE name IN
                    ('rol_mostrador','rol_flota','rol_auditoria')),
                   (SELECT COUNT(*) FROM sys.database_principals WHERE name IN
                    ('andisa_mostrador','andisa_flota','andisa_auditoria')),
                   (SELECT COUNT(*) FROM sys.database_role_members rm
                    JOIN sys.database_principals r ON r.principal_id=rm.role_principal_id
                    JOIN sys.database_principals u ON u.principal_id=rm.member_principal_id
                    WHERE r.name IN ('rol_mostrador','rol_flota','rol_auditoria')
                      AND u.name='andisa_'+SUBSTRING(r.name,5,30))
            """, "3");
        using var reader = command.ExecuteReader();
        reader.Read();
        var result = $"{reader.GetInt32(0)} roles, {reader.GetInt32(1)} usuarios, {reader.GetInt32(2)} membresías";
        Console.WriteLine("  " + result);
        if (reader.GetInt32(0) != 3 || reader.GetInt32(1) != 3 || reader.GetInt32(2) != 3) failures++;
    }
    var unit3 = Path.Combine(root, "Unidad_III", "Verificar-Accesos.ps1");
    failures += await Run("Unidad III | Permisos reales", "pwsh", $"-NoProfile -File \"{unit3}\"", root);
    try
    {
        Console.WriteLine("Unidad IV | Transacciones y dos sesiones");
        await VerifyConcurrency();
    }
    catch (Exception error)
    {
        Console.WriteLine("Error original: " + error.Message);
        failures++;
    }
    var test5 = Path.Combine(root, "Unidad_V", "verificar_bantec.py");
    if (File.Exists(test5))
        failures += await Run("Unidad V | Procedimientos y bajas en copia de BANTEC",
            "python", $"-X utf8 \"{test5}\"", root);
    else
    {
        Console.WriteLine("Unidad V | Falta el verificador Unidad_V/verificar_bantec.py.");
        failures++;
    }
    Console.WriteLine(failures == 0 ? "Todas las unidades anteriores pasaron." : $"{failures} comprobación(es) fallaron.");
    if (failures > 0) Environment.ExitCode = 1;
}

async Task VerifyConcurrency()
{
    using var a = (SqlConnection)Open("3", "(localdb)", "MSSQLLocalDB", "ANDISA", "", "", "", false);
    using var b = (SqlConnection)Open("3", "(localdb)", "MSSQLLocalDB", "ANDISA", "", "", "", false);
    using var available = new SqlCommand("""
        SELECT TOP (1) v.numeco,v.numsuc
        FROM dbo.vehiculos v JOIN dbo.vehiculo_estado e ON e.numeco=v.numeco
        WHERE e.estatus='D' ORDER BY v.numeco
        """, a);
    using var selected = available.ExecuteReader();
    if (!selected.Read()) throw new Exception("No hay un vehículo disponible para la prueba.");
    var vehicle = selected.GetString(0);
    var branch = selected.GetInt16(1);
    selected.Close();
    using var before = new SqlCommand(
        "SELECT COUNT(*) FROM dbo.contratos_renta WHERE numeco=@v", a);
    before.Parameters.Add("@v", SqlDbType.VarChar, 12).Value = vehicle;
    var original = Convert.ToInt32(before.ExecuteScalar());
    using var aTransaction = a.BeginTransaction();
    SqlTransaction? bTransaction = null;
    try
    {
        using (var rentA = new SqlCommand(
            "EXEC dbo.REGISTRAR_RENTA 1,1,@s,@v,'20261211','20261213',250", a, aTransaction))
        {
            rentA.Parameters.Add("@s", SqlDbType.SmallInt).Value = branch;
            rentA.Parameters.Add("@v", SqlDbType.VarChar, 12).Value = vehicle;
            rentA.ExecuteNonQuery();
        }
        bTransaction = b.BeginTransaction();
        var bSession = Convert.ToInt32(new SqlCommand("SELECT @@SPID", b, bTransaction).ExecuteScalar());
        var pending = Task.Run(() =>
        {
            using var rentB = new SqlCommand(
                "EXEC dbo.REGISTRAR_RENTA 1,1,@s,@v,'20261211','20261213',100", b, bTransaction)
            { CommandTimeout = 20 };
            rentB.Parameters.Add("@s", SqlDbType.SmallInt).Value = branch;
            rentB.Parameters.Add("@v", SqlDbType.VarChar, 12).Value = vehicle;
            rentB.ExecuteNonQuery();
        });
        string? wait = null;
        for (var attempt = 0; attempt < 120; attempt++)
        {
            using var monitor = new SqlCommand("""
                SELECT wait_type FROM sys.dm_exec_requests
                WHERE session_id=@spid AND blocking_session_id=@@SPID
                  AND wait_type LIKE 'LCK[_]M[_]%'
                """, a, aTransaction);
            monitor.Parameters.Add("@spid", SqlDbType.Int).Value = bSession;
            wait = monitor.ExecuteScalar() as string;
            if (wait is not null) break;
            await Task.Delay(50);
        }
        if (wait is null) throw new Exception("La segunda sesión no esperó por el bloqueo.");
        Console.WriteLine($"  Sesión B esperó por A: {wait}");
        aTransaction.Rollback();
        await pending;
        using var verify = new SqlCommand("""
            SELECT COUNT(*) FROM dbo.contratos_renta WHERE numeco=@v
            """, b, bTransaction);
        verify.Parameters.Add("@v", SqlDbType.VarChar, 12).Value = vehicle;
        var current = Convert.ToInt32(verify.ExecuteScalar());
        if (current != original + 1) throw new Exception("La segunda sesión no completó una sola renta.");
        Console.WriteLine("  Tras la reversión de A, B creó una sola renta en su transacción.");
    }
    finally
    {
        if (aTransaction.Connection is not null) aTransaction.Rollback();
        if (bTransaction?.Connection is not null) bTransaction.Rollback();
        bTransaction?.Dispose();
    }
    using var after = new SqlCommand(
        "SELECT COUNT(*) FROM dbo.contratos_renta WHERE numeco=@v", a);
    after.Parameters.Add("@v", SqlDbType.VarChar, 12).Value = vehicle;
    if (Convert.ToInt32(after.ExecuteScalar()) != original)
        throw new Exception("La prueba modificó los contratos de la base de trabajo.");
    Console.WriteLine("  Las dos transacciones de prueba se revirtieron.");
}

static async Task<int> Run(string title, string file, string arguments, string workingDirectory)
{
    Console.WriteLine(title);
    try
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo(file, arguments)
            {
                WorkingDirectory = workingDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };
        process.Start();
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        Console.WriteLine((await output).Trim());
        var stderr = (await error).Trim();
        if (stderr.Length > 0) Console.WriteLine(stderr);
        return process.ExitCode == 0 ? 0 : 1;
    }
    catch (Exception exception)
    {
        Console.WriteLine("Error original: " + exception.Message);
        return 1;
    }
}

async Task ProbeConnections()
{
    var success = new Dictionary<string, bool> { ["3"] = false, ["1"] = false, ["2"] = false };
    foreach (var (choice, name, provider) in new[]
    {
        ("3", "SQL Server nativo", ""),
        ("1", "ODBC", ""),
        ("2", "OLE DB", "MSOLEDBSQL"),
        ("2", "OLE DB alternativo", "SQLOLEDB")
    })
    {
        try
        {
            using var connection = Open(choice, "(localdb)", "MSSQLLocalDB", "ANDISA",
                                        "", "", provider, false);
            Console.WriteLine($"{name}: conectado a {connection.Database}");
            ShowVehicles(connection, choice);
            TestInsertWithRollback(connection, choice);
            success[choice] = true;
        }
        catch (Exception exception)
        {
            Console.WriteLine($"{name}: {exception.Message}");
        }
    }
    if (!success.Values.All(x => x)) Environment.ExitCode = 1;
}

static string LocalDbPipe()
{
    using var process = new Process
    {
        StartInfo = new ProcessStartInfo("SqlLocalDB", "info MSSQLLocalDB")
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true
        }
    };
    process.Start();
    var info = process.StandardOutput.ReadToEnd();
    process.WaitForExit();
    var position = info.IndexOf("np:", StringComparison.OrdinalIgnoreCase);
    return position < 0 ? "" : info[position..].Split('\r', '\n')[0].Trim();
}
