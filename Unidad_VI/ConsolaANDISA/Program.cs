using System.Data.Common;
using System.Data.Odbc;
using System.Data.OleDb;
using System.Diagnostics;
using System.Text;
using Microsoft.Data.SqlClient;

static bool Interactiva() => !Console.IsInputRedirected && !Console.IsOutputRedirected;

static void Texto(string texto, ConsoleColor color = ConsoleColor.Cyan, bool linea = true)
{
    if (Interactiva()) Console.ForegroundColor = color;
    if (linea) Console.WriteLine(texto);
    else Console.Write(texto);
    if (Interactiva()) Console.ResetColor();
}

static void Separador() =>
    Texto("  " + new string('─', Interactiva() ? Math.Clamp(Console.WindowWidth - 5, 1, 68) : 68), ConsoleColor.DarkCyan);

static void Pantalla(string titulo)
{
    if (Interactiva()) Console.Clear();
    Texto("\n  ANDISA    /    Renta de vehículos");
    Separador();
    Texto($"  {titulo}\n", ConsoleColor.White);
}

static void Opcion(string numero, string nombre, string detalle = "")
{
    Texto($"  [{numero}]  ", ConsoleColor.Cyan, false);
    Console.WriteLine(detalle == "" ? nombre : $"{nombre,-21} {detalle}");
}

static void Pausa()
{
    if (!Interactiva()) return;
    Texto("\n  Presiona Enter para volver al menú.", ConsoleColor.Yellow);
    Console.ReadLine();
}

static string Leer(string pregunta, string predeterminado = "")
{
    Texto($"  {pregunta}: ", ConsoleColor.Cyan, false);
    string valor = Console.ReadLine()?.Trim() ?? throw new EndOfStreamException();
    return valor == "" ? predeterminado : valor;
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

static void Sesion(string tipo)
{
    string proveedor = tipo switch { "1" => "ODBC", "2" => "OLE DB", _ => "SQL Server" };
    Pantalla($"02 / Servidor y base de datos    ·    {proveedor}");
    Console.WriteLine("  Presiona Enter para aceptar el valor entre corchetes.\n");
    string servidor = Leer(tipo == "1" ? "Servidor o DSN=nombre [(localdb)]" : "Servidor [(localdb)]", "(localdb)");
    bool local = servidor.Equals("(localdb)", StringComparison.OrdinalIgnoreCase);
    string instancia = Leer(local ? "Instancia [MSSQLLocalDB]" : "Instancia", local ? "MSSQLLocalDB" : "");
    string baseDatos = Leer("Base de datos [ANDISA]", "ANDISA");
    string origen = instancia == "" ? servidor : servidor + "\\" + instancia;
    Texto("\n  Conectando con Windows...", ConsoleColor.Yellow);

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
        datos["Trusted_Connection"] = "Yes";
    }
    else
    {
        if (tipo == "2") datos["Provider"] = "SQLOLEDB";
        if (tipo == "3" && local) datos["TrustServerCertificate"] = true;
        datos["Data Source"] = tipo == "2" && local ? CanalLocal(instancia) : origen;
        datos["Initial Catalog"] = baseDatos;
        datos["Integrated Security"] = "SSPI";
    }
    conexion.ConnectionString = datos.ConnectionString;
    conexion.Open();
    using var identidad = conexion.CreateCommand();
    identidad.CommandText = "SELECT ORIGINAL_LOGIN()";
    string cuenta = Convert.ToString(identidad.ExecuteScalar())!;
    do
    {
        Pantalla($"03 / Operaciones    ·    {proveedor}");
        Texto($"  {conexion.Database}  ·  Windows: {cuenta}\n", ConsoleColor.Green);
        try
        {
            if (!Operacion(conexion)) return;
        }
        catch (Exception error) when (error is not EndOfStreamException && conexion.State == System.Data.ConnectionState.Open)
        {
            Texto($"\n  Error: {error.Message}", ConsoleColor.Red);
        }
        Pausa();
    } while (Interactiva());
}

static bool Operacion(DbConnection conexion)
{
    using var consulta = conexion.CreateCommand();
    consulta.CommandText = "SELECT numeco, marca, modelo FROM dbo.vehiculos ORDER BY numeco";
    Texto($"  {"Unidad",-15}{"Marca",-24}Modelo");
    Separador();
    int total = 0;
    using (var filas = consulta.ExecuteReader())
        while (filas.Read())
        {
            Console.WriteLine($"  {filas[0],-15}{filas[1],-24}{filas[2]}");
            total++;
        }
    Separador();
    Console.WriteLine($"  Total de vehículos: {total}\n");

    Opcion("1", "Registrar mantenimiento");
    Opcion("2", "Finalizar mantenimiento y guardar costo");
    Opcion("3", "Registrar renta");
    Opcion("4", "Consultar bitácora de cambios");
    Opcion("5", "Consultar historial de mantenimientos");
    Opcion("0", "Desconectar");
    string accion = Leer("Operación [0]", "0");
    if (accion == "0") return false;
    if (accion == "4")
    {
        Pantalla("Bitácora  /  Últimos 10 cambios");
        consulta.CommandText = "SELECT TOP (10) fecha_reg, tabla_afectada, accion, referencia FROM dbo.auditoria_cambios ORDER BY idaudit DESC";
        Texto($"  {"Fecha y hora",-22}{"Tabla",-28}Acción y referencia");
        Separador();
        using var cambios = consulta.ExecuteReader();
        if (!cambios.HasRows) Console.WriteLine("  Sin cambios registrados.");
        while (cambios.Read()) Console.WriteLine($"  {cambios[0]:dd/MM/yyyy HH:mm:ss}   {cambios[1],-28}{cambios[2]}\n    {cambios[3]}");
        Separador();
        return true;
    }
    if (accion is "2" or "5")
    {
        MostrarHistorial(conexion);
        if (accion == "5") return true;
    }
    using var cambio = conexion.CreateCommand();
    if (accion == "3")
    {
        foreach (var (titulo, sql) in new[] {
            ("Clientes", "SELECT clave, nomcompleto FROM dbo.clientes ORDER BY clave"),
            ("Empleados activos", "SELECT clave, nomcompleto FROM dbo.empleados WHERE activo = 1 ORDER BY clave"),
            ("Sucursales", "SELECT numsuc, descrip FROM dbo.sucursales ORDER BY numsuc"),
            ("Unidades disponibles", "SELECT numeco, 'Disponible' FROM dbo.vehiculo_estado WHERE estatus = 'D'") })
        {
            Texto($"\n  {titulo}");
            consulta.CommandText = sql;
            using var lista = consulta.ExecuteReader();
            while (lista.Read()) Console.WriteLine($"  {lista[0],-10} {lista[1]}");
        }
        int cliente = int.Parse(Leer("Clave del cliente"));
        int empleado = int.Parse(Leer("Clave del empleado"));
        short sucursal = short.Parse(Leer("Sucursal"));
        string unidad = Unidad();
        DateTime inicio = DateTime.ParseExact(Leer("Inicio (dd/MM/aaaa)"), "dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
        DateTime fin = DateTime.ParseExact(Leer("Fin (dd/MM/aaaa)"), "dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
        if (fin < inicio) throw new ArgumentException("La fecha final debe ser igual o posterior al inicio.");
        cambio.CommandText = "EXEC dbo.REGISTRAR_RENTA " + Parametros(cambio, cliente, empleado, sucursal, unidad, inicio, fin);
        Texto($"  Renta de {unidad} para cliente {cliente} del {inicio:dd/MM/yyyy} al {fin:dd/MM/yyyy} sin anticipo.");
        if (!Confirmar()) return true;
        cambio.ExecuteNonQuery();
        Texto($"  Renta guardada en {conexion.Database} para {unidad}.", ConsoleColor.Green);
        return true;
    }
    if (accion == "1")
    {
        string unidad = Unidad();
        string descripcion = Leer("Descripción");
        if (descripcion.Length is < 1 or > 80) throw new ArgumentException("Escribe de 1 a 80 caracteres.");
        cambio.CommandText = $"SET NOCOUNT ON; INSERT INTO dbo.mantenimientos (numeco, descripcion) VALUES ({Parametros(cambio, unidad, descripcion)}); SELECT CAST(SCOPE_IDENTITY() AS int); SET NOCOUNT OFF;";
        Texto($"  Nuevo mantenimiento de {unidad} · {descripcion}");
    }
    else if (accion == "2")
    {
        int id = int.Parse(Leer("Folio de mantenimiento"));
        if (!decimal.TryParse(Leer("Costo (ej. 350.50)"), System.Globalization.NumberStyles.AllowDecimalPoint,
            System.Globalization.CultureInfo.InvariantCulture, out decimal costo) || costo < 0 || decimal.Round(costo, 2) != costo)
            throw new ArgumentException("Escribe un costo positivo o cero, con máximo dos decimales.");
        cambio.CommandText = $"SET NOCOUNT ON; UPDATE dbo.mantenimientos SET fechafin = GETDATE(), costo = {Parametros(cambio, costo)} WHERE idmanto = {Parametros(cambio, id)} AND fechafin IS NULL; SELECT CASE WHEN @@ROWCOUNT = 1 THEN {id} END; SET NOCOUNT OFF;";
        Texto($"  Finalizar mantenimiento #{id} por ${costo:F2}");
    }
    else throw new ArgumentException("Elige una operación del menú.");
    if (!Confirmar()) return true;
    object? folio = cambio.ExecuteScalar();
    if (folio is null or DBNull) throw new InvalidOperationException("No se encontró un mantenimiento abierto con ese folio.");
    Texto($"  Mantenimiento #{folio} guardado en {conexion.Database}.", ConsoleColor.Green);
    MostrarHistorial(conexion);
    return true;
}

static string Unidad()
{
    string unidad = Leer("Unidad (ej. ECO-01)").ToUpperInvariant();
    if (unidad.Length is < 1 or > 12) throw new ArgumentException("Unidad inválida.");
    return unidad;
}

static bool Confirmar()
{
    if (Leer("¿Guardar en la base de datos? [s/N]").Equals("s", StringComparison.OrdinalIgnoreCase)) return true;
    Texto("  Operación cancelada.", ConsoleColor.Yellow);
    return false;
}

static string Parametros(DbCommand comando, params object[] valores)
{
    var nombres = new List<string>();
    foreach (object valor in valores)
    {
        var parametro = comando.CreateParameter();
        parametro.ParameterName = $"@p{comando.Parameters.Count}";
        parametro.Value = valor;
        comando.Parameters.Add(parametro);
        nombres.Add(comando is SqlCommand ? parametro.ParameterName : "?");
    }
    return string.Join(", ", nombres);
}

static void MostrarHistorial(DbConnection conexion)
{
    using var consulta = conexion.CreateCommand();
    consulta.CommandText = "SELECT idmanto, numeco, fechaini, fechafin, costo, descripcion FROM dbo.mantenimientos ORDER BY idmanto DESC";
    Texto("\n  Mantenimientos");
    Separador();
    Texto($"  {"Folio",-9}{"Unidad",-15}{"Inicio",-14}{"Fin",-14}Costo");
    using var filas = consulta.ExecuteReader();
    if (!filas.HasRows) Console.WriteLine("  Sin mantenimientos registrados.");
    while (filas.Read())
    {
        string fin = filas.IsDBNull(3) ? "Abierto" : filas.GetDateTime(3).ToString("dd/MM/yyyy");
        Console.WriteLine($"  {filas[0],-9}{filas[1],-15}{filas[2],-14:dd/MM/yyyy}{fin,-14}${filas[4]:F2}\n    {filas[5]}");
    }
    Separador();
}

Console.OutputEncoding = Encoding.UTF8;
while (true)
{
    try
    {
        Pantalla("01 / Elige el tipo de conexión");
        Opcion("1", "ODBC", "Driver 17 for SQL Server");
        Opcion("2", "OLE DB", "SQLOLEDB");
        Opcion("3", "SQL Server", "Microsoft.Data.SqlClient");
        Console.WriteLine();
        Opcion("0", "Salir");
        Separador();
        string tipo = Leer("Opción");
        if (tipo == "0") { if (Interactiva()) Console.Clear(); break; }
        if (tipo is not ("1" or "2" or "3")) throw new ArgumentException("Elige del 0 al 3.");
        Sesion(tipo);
    }
    catch (EndOfStreamException) { break; }
    catch (Exception error)
    {
        Texto($"\n  Error: {error.Message}", ConsoleColor.Red);
        Pausa();
    }
}
