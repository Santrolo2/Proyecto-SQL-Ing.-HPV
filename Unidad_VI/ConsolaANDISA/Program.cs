using System.Data.Common;
using System.Data.Odbc;
using System.Data.OleDb;
using System.Diagnostics;
using Microsoft.Data.SqlClient;

static string Leer(string pregunta, string predeterminado = "")
{
    Console.Write(pregunta + ": ");
    string valor = Console.ReadLine()?.Trim() ?? "";
    return valor == "" ? predeterminado : valor;
}

static string Clave()
{
    Console.Write("Contraseña: ");
    if (Console.IsInputRedirected) return Console.ReadLine() ?? "";
    string clave = "";
    while (true)
    {
        var tecla = Console.ReadKey(true);
        if (tecla.Key == ConsoleKey.Enter) { Console.WriteLine(); return clave; }
        if (tecla.Key == ConsoleKey.Backspace && clave.Length > 0) clave = clave[..^1];
        else if (!char.IsControl(tecla.KeyChar)) clave += tecla.KeyChar;
    }
}

// SQLOLEDB necesita el canal que LocalDB asigna al iniciar la instancia.
static string CanalLocal(string instancia)
{
    var inicio = new ProcessStartInfo("SqlLocalDB") { RedirectStandardOutput = true, UseShellExecute = false };
    inicio.ArgumentList.Add("start");
    inicio.ArgumentList.Add(instancia);
    using var proceso = Process.Start(inicio)!;
    string salida = proceso.StandardOutput.ReadToEnd();
    proceso.WaitForExit();
    if (proceso.ExitCode != 0) throw new Exception(salida);
    inicio.ArgumentList[0] = "info";
    using var info = Process.Start(inicio)!;
    string datos = info.StandardOutput.ReadToEnd();
    int pos = datos.IndexOf("np:", StringComparison.OrdinalIgnoreCase);
    if (pos < 0) throw new Exception(datos);
    return datos[pos..].Split('\r', '\n')[0].Trim();
}

try
{
    Console.WriteLine("ANDISA | Renta de vehículos");
    string tipo = Leer("1. ODBC   2. OLE DB   3. SQL Server");
    string servidor = Leer("Servidor o DSN=nombre [(localdb)]", "(localdb)");
    bool local = servidor.Equals("(localdb)", StringComparison.OrdinalIgnoreCase);
    string instancia = Leer(local ? "Instancia [MSSQLLocalDB]" : "Instancia", local ? "MSSQLLocalDB" : "");
    string baseDatos = Leer("Base de datos [ANDISA]", "ANDISA");
    string usuario = Leer("Usuario SQL [Enter para Windows]");
    string clave = Clave();
    string origen = instancia == "" ? servidor : servidor + "\\" + instancia;

    using DbConnection conexion = tipo switch
    {
        "1" => new OdbcConnection(),
        "2" => new OleDbConnection(),
        "3" => new SqlConnection(),
        _ => throw new ArgumentException("Elige 1, 2 o 3.")
    };

    DbConnectionStringBuilder datos = tipo == "1" ? new OdbcConnectionStringBuilder() : new();
    if (tipo == "1")
    {
        if (servidor.StartsWith("DSN=", StringComparison.OrdinalIgnoreCase))
            datos["DSN"] = servidor[4..];
        else
        {
            datos["Driver"] = "ODBC Driver 17 for SQL Server";
            datos["Server"] = origen;
        }
        datos["Database"] = baseDatos;
        if (usuario == "") datos["Trusted_Connection"] = "Yes";
        else { datos["UID"] = usuario; datos["PWD"] = clave; }
    }
    else
    {
        if (tipo == "2") datos["Provider"] = "SQLOLEDB";
        if (tipo == "3" && local) datos["TrustServerCertificate"] = true;
        datos["Data Source"] = tipo == "2" && local ? CanalLocal(instancia) : origen;
        datos["Initial Catalog"] = baseDatos;
        if (usuario == "") datos["Integrated Security"] = "SSPI";
        else { datos["User ID"] = usuario; datos["Password"] = clave; }
    }
    conexion.ConnectionString = datos.ConnectionString;
    conexion.Open();
    Console.WriteLine($"Conectado a {conexion.Database}");

    using var consulta = conexion.CreateCommand();
    consulta.CommandText = "SELECT numeco, marca, modelo FROM dbo.vehiculos ORDER BY numeco";
    Console.WriteLine("Unidad     Marca         Modelo");
    using (var filas = consulta.ExecuteReader())
        while (filas.Read())
            Console.WriteLine($"{filas[0],-10} {filas[1],-13} {filas[2]}");

    if (Leer("¿Registrar un mantenimiento? [s/N]").ToLowerInvariant() != "s") return;
    using var alta = conexion.CreateCommand();
    string valores = tipo == "3" ? "@unidad, @descripcion" : "?, ?";
    alta.CommandText = $"INSERT INTO dbo.mantenimientos (numeco, descripcion) VALUES ({valores})";
    foreach (string nombre in new[] { "@unidad", "@descripcion" })
    {
        var parametro = alta.CreateParameter();
        parametro.ParameterName = nombre;
        parametro.Value = Leer(nombre == "@unidad" ? "Unidad" : "Descripción");
        alta.Parameters.Add(parametro);
    }
    Console.WriteLine($"Mantenimientos registrados: {alta.ExecuteNonQuery()}");
}
catch (Exception error)
{
    Console.WriteLine(error.Message);
    Environment.ExitCode = 1;
}
