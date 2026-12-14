// =====================================================================
//  ANDISA - Prueba de conexión (SQL Server) | Consola C# / .NET 10
//  Conexión por 3 medios: Microsoft.Data.SqlClient, OleDb y ODBC
//  Paquetes NuGet necesarios:
//     dotnet add package Microsoft.Data.SqlClient
//     dotnet add package System.Data.OleDb
//     dotnet add package System.Data.Odbc
// =====================================================================
using System.Data;
using System.Data.Common;
using System.Data.Odbc;
using System.Data.OleDb;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace AndisaConsola;

enum Medio { SqlClient = 1, OleDb = 2, Odbc = 3 }

class Program
{
    // ---------- Estado global ----------
    static string servidor = @"(localdb)\MSSQLLocalDB";
    static bool authWindows = false;
    static string usuario = "";
    static string password = "";

    static DbConnection con = null!;   // SqlConnection / OleDbConnection / OdbcConnection
    static DbTransaction? tx;          // transacción activa (null si no hay)
    static Medio medio;
    static string detalle = "";

    // =================================================================
    //  MENÚ DE CONEXIÓN
    // =================================================================
    static void Main()
    {
        try { Console.OutputEncoding = Encoding.UTF8; } catch { }

        while (true)
        {
            Console.Clear();
            Titulo("ANDISA - CONEXIÓN A LA BASE DE DATOS");
            Console.WriteLine("  Servidor : " + servidor);
            Console.WriteLine("  Acceso   : " + (authWindows ? "Autenticación de Windows" : "SQL Server (usuario: " + (usuario == "" ? "sin configurar" : usuario) + ")"));
            Console.WriteLine();
            Console.WriteLine("  Conectar mediante:");
            Console.WriteLine("    1. Clases nativas de .NET (SqlClient)");
            Console.WriteLine("    2. OleDb");
            Console.WriteLine("    3. ODBC");
            Console.WriteLine("    4. Configurar servidor / usuario SQL");
            Console.WriteLine("  Usuarios y contraseñas: 5_ANDISA_roles_usuarios.sql");
            Console.WriteLine("    0. Salir");
            Console.WriteLine();
            Console.Write("  Opción: ");
            string op = (Console.ReadLine() ?? "").Trim();

            if (op == "0") return;
            if (op == "4") { ConfigurarServidor(); continue; }

            if (op == "1" || op == "2" || op == "3")
            {
                if (!authWindows && (usuario == "" || password == ""))
                {
                    ConfigurarServidor();
                    if (!authWindows && (usuario == "" || password == "")) continue;
                }
                Medio m = (Medio)int.Parse(op);
                Console.WriteLine();
                Console.WriteLine("  Intentando conectar por " + m + "...");

                if (Conectar(m, out string errores))
                {
                    MenuPrincipal();
                    try { con.Close(); } catch { }
                    con.Dispose();
                }
                else
                {
                    Console.WriteLine();
                    Color(ConsoleColor.Red, "  ERROR: no se pudo establecer la conexión por " + m + ".");
                    Console.WriteLine(errores);
                    Pausa();
                }
            }
        }
    }

    static void ConfigurarServidor()
    {
        Console.Clear();
        Titulo("CONFIGURAR SERVIDOR");
        Console.Write("  Servidor/instancia [" + servidor + "] (ej. localhost, .\\SQLEXPRESS): ");
        string s = (Console.ReadLine() ?? "").Trim();
        if (s != "") servidor = s;

        Console.Write("  ¿Usar autenticación de Windows? (S/N) [" + (authWindows ? "S" : "N") + "]: ");
        string respuesta = (Console.ReadLine() ?? "").Trim().ToUpper();
        if (respuesta == "S" || respuesta == "N") authWindows = respuesta == "S";

        if (!authWindows)
        {
            Console.Write("  Usuario: ");
            usuario = (Console.ReadLine() ?? "").Trim();
            Console.Write("  Contraseña: ");
            password = LeerPasswordOculta();
        }
    }

    static string LeerPasswordOculta()
    {
        var sb = new StringBuilder();
        while (true)
        {
            ConsoleKeyInfo k = Console.ReadKey(true);
            if (k.Key == ConsoleKey.Enter) { Console.WriteLine(); break; }
            if (k.Key == ConsoleKey.Backspace) { if (sb.Length > 0) sb.Length--; continue; }
            if (k.KeyChar != '\0') sb.Append(k.KeyChar);
        }
        return sb.ToString();
    }

    // =================================================================
    //  CONEXIÓN (3 medios, con varios proveedores/drivers de respaldo)
    // =================================================================
    static List<(string Nombre, string Cadena)> Candidatos(Medio m)
    {
        var l = new List<(string, string)>();

        if (m == Medio.SqlClient)
        {
            string auth = authWindows ? "Integrated Security=SSPI;" : $"User Id={usuario};Password='{password}';";
            l.Add(("Microsoft.Data.SqlClient",
                   $"Server={servidor};Database=ANDISA;{auth}TrustServerCertificate=True;Connect Timeout=8;"));
        }
        else if (m == Medio.OleDb)
        {
            string auth = authWindows ? "Integrated Security=SSPI;" : $"User ID={usuario};Password=\"{password}\";";
            string baseCs = $"Data Source={servidor};Initial Catalog=ANDISA;{auth}Connect Timeout=8;";
            l.Add(("MSOLEDBSQL19", "Provider=MSOLEDBSQL19;" + baseCs + "Use Encryption for Data=Optional;"));
            l.Add(("MSOLEDBSQL", "Provider=MSOLEDBSQL;" + baseCs));
            l.Add(("SQLOLEDB (heredado)", "Provider=SQLOLEDB;" + baseCs));
        }
        else
        {
            string auth = authWindows ? "Trusted_Connection=Yes;" : $"Uid={usuario};Pwd={{{password}}};";
            string baseCs = $"Server={servidor};Database=ANDISA;{auth}";
            l.Add(("ODBC Driver 18 for SQL Server", "Driver={ODBC Driver 18 for SQL Server};" + baseCs + "TrustServerCertificate=Yes;"));
            l.Add(("ODBC Driver 17 for SQL Server", "Driver={ODBC Driver 17 for SQL Server};" + baseCs + "TrustServerCertificate=Yes;"));
            l.Add(("SQL Server (heredado)", "Driver={SQL Server};" + baseCs));
        }
        return l;
    }

    static DbConnection Crear(Medio m, string cadena)
    {
        return m switch
        {
            Medio.SqlClient => new SqlConnection(cadena),
            Medio.OleDb => new OleDbConnection(cadena),
            _ => new OdbcConnection(cadena)
        };
    }

    static bool Conectar(Medio m, out string errores)
    {
        var sb = new StringBuilder();

        foreach (var c in Candidatos(m))
        {
            DbConnection? nueva = null;
            try
            {
                nueva = Crear(m, c.Cadena);
                nueva.Open();

                using (DbCommand cmd = nueva.CreateCommand())
                {
                    cmd.CommandText = "SELECT DB_NAME()";
                    string db = Convert.ToString(cmd.ExecuteScalar()) ?? "";
                    if (!db.Equals("ANDISA", StringComparison.OrdinalIgnoreCase))
                        throw new Exception($"Se conectó a '{db}' en lugar de ANDISA.");
                }

                con = nueva;
                medio = m;
                detalle = c.Nombre;
                errores = "";
                return true;
            }
            catch (Exception ex)
            {
                sb.AppendLine("    - " + c.Nombre + ": " + ex.Message.Replace("\r", " ").Replace("\n", " "));
                nueva?.Dispose();
            }
        }

        errores = sb.ToString();
        return false;
    }

    // =================================================================
    //  MENÚ PRINCIPAL (tras conectar)
    // =================================================================
    static void MenuPrincipal()
    {
        while (true)
        {
            Console.Clear();
            Titulo("ANDISA - MENÚ PRINCIPAL");
            Color(ConsoleColor.Green, $"  Conectado por {medio} ({detalle}) a {servidor}");
            Console.WriteLine();
            Console.WriteLine("  --- CONSULTAS ---");
            Console.WriteLine("   1. Clientes");
            Console.WriteLine("   2. Vehículos y su estatus");
            Console.WriteLine("   3. Mantenimientos");
            Console.WriteLine("   4. Contratos de renta (vista vcontratos)");
            Console.WriteLine();
            Console.WriteLine("  --- ALTAS ---");
            Console.WriteLine("   5. Registrar cliente");
            Console.WriteLine("   6. Registrar vehículo");
            Console.WriteLine("   7. Registrar mantenimiento");
            Console.WriteLine();
            Console.WriteLine("  --- BAJAS ---");
            Console.WriteLine("   8. Eliminar cliente");
            Console.WriteLine("   9. Eliminar vehículo");
            Console.WriteLine("  10. Eliminar mantenimiento");
            Console.WriteLine();
            Console.WriteLine("   0. Desconectar y volver al menú de conexión");
            Console.WriteLine();
            Console.Write("  Opción: ");
            string op = (Console.ReadLine() ?? "").Trim();

            switch (op)
            {
                case "1": Accion("CLIENTES", ListarClientes); break;
                case "2": Accion("VEHÍCULOS", ListarVehiculos); break;
                case "3": Accion("MANTENIMIENTOS", ListarMantenimientos); break;
                case "4": Accion("CONTRATOS DE RENTA", ListarContratos); break;
                case "5": Accion("REGISTRAR CLIENTE", AltaCliente); break;
                case "6": Accion("REGISTRAR VEHÍCULO", AltaVehiculo); break;
                case "7": Accion("REGISTRAR MANTENIMIENTO", AltaMantenimiento); break;
                case "8": Accion("ELIMINAR CLIENTE", BajaCliente); break;
                case "9": Accion("ELIMINAR VEHÍCULO", BajaVehiculo); break;
                case "10": Accion("ELIMINAR MANTENIMIENTO", BajaMantenimiento); break;
                case "0": return;
            }
        }
    }

    // Ejecuta una acción con manejo uniforme de errores y cancelación
    static void Accion(string titulo, Action a)
    {
        Console.Clear();
        Titulo(titulo);
        try
        {
            a();
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine();
            Color(ConsoleColor.Yellow, "  Operación cancelada.");
        }
        catch (Exception ex)
        {
            Console.WriteLine();
            Color(ConsoleColor.Red, "  ERROR: " + ex.Message.Replace("\r", " ").Replace("\n", " "));
        }
        Pausa();
    }

    // =================================================================
    //  CONSULTAS
    // =================================================================
    const string SqlVehiculos =
        "SELECT v.numeco, v.marca, v.modelo, v.anio, v.placas, cat.nombre_cat AS categoria, " +
        "       s.descrip AS sucursal, " +
        "       CASE ve.estatus WHEN 'D' THEN 'DISPONIBLE' WHEN 'R' THEN 'RENTADO' WHEN 'M' THEN 'MANTENIMIENTO' END AS estatus, " +
        "       ve.saldo_pendiente " +
        "FROM vehiculos v " +
        "JOIN categorias_vehiculo cat ON cat.idcat = v.idcat " +
        "JOIN sucursales s ON s.numsuc = v.numsuc " +
        "JOIN vehiculo_estado ve ON ve.numeco = v.numeco " +
        "ORDER BY v.numeco";

    const string SqlClientes =
        "SELECT clave, nomcompleto, edad, genero, licencia, telefono, email FROM clientes ORDER BY clave";

    const string SqlMantenimientos =
        "SELECT m.idmanto, m.numeco, v.marca, v.modelo, m.fechaini, m.fechafin, m.descripcion, m.costo, " +
        "       CASE WHEN m.fechafin IS NULL THEN 'EN CURSO' ELSE 'CERRADO' END AS estado " +
        "FROM mantenimientos m JOIN vehiculos v ON v.numeco = m.numeco ORDER BY m.idmanto";

    static void ListarClientes() => Tabla(SqlClientes);

    static void ListarVehiculos() => Tabla(SqlVehiculos);

    static void ListarMantenimientos() => Tabla(SqlMantenimientos);

    static void ListarContratos()
    {
        Tabla("SELECT numcontrato, fechaini, fechafin, estatus_contrato AS est, nomcliente, numeco, marca, modelo, " +
              "tarifa_dia, saldo_pendiente FROM vcontratos ORDER BY numcontrato");
    }

    // =================================================================
    //  ALTAS
    // =================================================================
    static void AltaCliente()
    {
        Console.WriteLine("  (escribe /c en cualquier momento para cancelar)");
        Console.WriteLine();
        string ap = LeerTexto("Apellido paterno", 15).ToUpper();
        string am = LeerTexto("Apellido materno (Enter = vacío)", 15, false).ToUpper();
        string nom = LeerTexto("Nombre(s)", 20).ToUpper();
        DateTime nac = LeerFecha("Fecha de nacimiento (aaaa-mm-dd)", null);
        string gen = LeerGenero();
        string lic = LeerTexto("Licencia", 20).ToUpper();
        string dom = LeerTexto("Domicilio", 50).ToUpper();
        string tel = LeerTexto("Teléfono (Enter = vacío)", 15, false);
        string mail = LeerTexto("Email (Enter = ninguno)", 30, false);

        object? id = Escalar(
            "INSERT INTO clientes (appaterno, apmaterno, nombre, fechanac, genero, licencia, domicilio, telefono, email) " +
            "VALUES (@AP, @AM, @NOM, @NAC, @GEN, @LIC, @DOM, @TEL, @MAIL); " +
            "SELECT CAST(SCOPE_IDENTITY() AS INT)",
            "@AP", ap, "@AM", am, "@NOM", nom, "@NAC", nac, "@GEN", gen, "@LIC", lic,
            "@DOM", dom, "@TEL", tel, "@MAIL", mail == "" ? null : mail);

        Console.WriteLine();
        Color(ConsoleColor.Green, $"  Cliente registrado con clave {id}.");
    }

    static void AltaVehiculo()
    {
        Subtitulo("Sucursales");
        Tabla("SELECT numsuc, descrip FROM sucursales ORDER BY numsuc");
        Subtitulo("Categorías");
        Tabla("SELECT idcat, nombre_cat, tarifa_dia FROM categorias_vehiculo ORDER BY idcat");
        Console.WriteLine();
        Console.WriteLine("  (escribe /c en cualquier momento para cancelar)");

        string eco = LeerTexto("Número económico (ej. ECO-04)", 12).ToUpper();
        int suc = LeerInt("Sucursal");
        int cat = LeerInt("Categoría");
        string marca = LeerTexto("Marca", 20).ToUpper();
        string modelo = LeerTexto("Modelo", 20).ToUpper();
        int anio = LeerInt("Año");
        string placas = LeerTexto("Placas", 12).ToUpper();

        NoQuery("INSERT INTO vehiculos (numeco, numsuc, idcat, marca, modelo, anio, placas) " +
                "VALUES (@ECO, @SUC, @CAT, @MARCA, @MODELO, @ANIO, @PLACAS)",
                "@ECO", eco, "@SUC", suc, "@CAT", cat, "@MARCA", marca, "@MODELO", modelo, "@ANIO", anio, "@PLACAS", placas);

        Console.WriteLine();
        Color(ConsoleColor.Green, $"  Vehículo {eco} registrado (queda DISPONIBLE por trigger).");
    }

    static void AltaMantenimiento()
    {
        Tabla(SqlVehiculos);
        Console.WriteLine();
        Console.WriteLine("  (escribe /c en cualquier momento para cancelar)");

        string eco = LeerTexto("Número económico del vehículo", 12).ToUpper();
        string desc = LeerTexto("Descripción del mantenimiento", 80);
        decimal costo = LeerDecimal("Costo estimado (Enter = 0)", 0m);

        int id = Convert.ToInt32(Escalar(
            "EXEC dbo.REGISTRAR_MANTENIMIENTO @E, @D, @C",
            "@E", eco, "@D", desc, "@C", costo));

        Console.WriteLine();
        Color(ConsoleColor.Green, $"  Mantenimiento #{id} registrado. El vehículo {eco} queda en MANTENIMIENTO.");
    }

    // =================================================================
    //  BAJAS
    // =================================================================
    static void BajaCliente()
    {
        if (Tabla(SqlClientes) == 0) return;
        Console.WriteLine();
        Console.WriteLine("  (escribe /c en cualquier momento para cancelar)");

        int clave = LeerInt("Clave del cliente a eliminar");
        if (!Confirmar($"¿Eliminar al cliente {clave}?")) throw new OperationCanceledException();

        int filas = NoQuery("DELETE FROM clientes WHERE clave = @C", "@C", clave);

        Console.WriteLine();
        if (filas == 0) Color(ConsoleColor.Yellow, "  No existe un cliente con esa clave.");
        else Color(ConsoleColor.Green, "  Cliente eliminado.");
    }

    static void BajaVehiculo()
    {
        if (Tabla(SqlVehiculos) == 0) return;
        Console.WriteLine();
        Console.WriteLine("  (escribe /c en cualquier momento para cancelar)");

        string eco = LeerTexto("Número económico a eliminar", 12).ToUpper();
        if (!Confirmar($"¿Eliminar el vehículo {eco}?")) throw new OperationCanceledException();

        // vehiculo_estado se borra solo (ON DELETE CASCADE)
        int filas = NoQuery("DELETE FROM vehiculos WHERE numeco = @E", "@E", eco);

        Console.WriteLine();
        if (filas == 0) Color(ConsoleColor.Yellow, "  No existe un vehículo con ese número económico.");
        else Color(ConsoleColor.Green, "  Vehículo eliminado.");
    }

    static void BajaMantenimiento()
    {
        if (Tabla(SqlMantenimientos) == 0) return;
        Console.WriteLine();
        Console.WriteLine("  (escribe /c en cualquier momento para cancelar)");

        int id = LeerInt("Id del mantenimiento a eliminar");
        if (!Confirmar($"¿Eliminar el mantenimiento {id}?")) throw new OperationCanceledException();

        EnTransaccion(() =>
        {
            // Si seguía abierto, el vehículo estaba en 'M' y debe quedar disponible
            object? ecoAbierto = Escalar("SELECT numeco FROM mantenimientos WHERE idmanto = @I AND fechafin IS NULL", "@I", id);

            int filas = NoQuery("DELETE FROM mantenimientos WHERE idmanto = @I", "@I", id);
            if (filas == 0) throw new Exception("No existe un mantenimiento con ese id.");

            if (ecoAbierto != null)
                NoQuery("UPDATE vehiculo_estado SET estatus = 'D' WHERE numeco = @E AND estatus = 'M'",
                        "@E", Convert.ToString(ecoAbierto) ?? "");
        });

        Console.WriteLine();
        Color(ConsoleColor.Green, "  Mantenimiento eliminado.");
    }

    // =================================================================
    //  ACCESO A DATOS (funciona igual con los 3 medios)
    // =================================================================
    // Los parámetros se pasan como pares: "@NOMBRE", valor, ...
    // - SqlClient usa parámetros con nombre.
    // - OleDb y ODBC solo aceptan marcadores posicionales (?), así que el
    //   SQL se transforma y los parámetros se agregan en el orden en que
    //   aparecen en la consulta.
    static DbCommand Cmd(string sql, object?[] kv)
    {
        DbCommand cmd = con.CreateCommand();
        cmd.Transaction = tx;

        var valores = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i + 1 < kv.Length; i += 2)
            valores[(string)kv[i]!] = kv[i + 1];

        if (medio == Medio.SqlClient)
        {
            cmd.CommandText = sql;
            foreach (var p in valores)
                AgregarParametro(cmd, p.Key, p.Value);
        }
        else
        {
            cmd.CommandText = Regex.Replace(sql, @"@\w+", "?");
            foreach (Match m in Regex.Matches(sql, @"@\w+"))
            {
                if (!valores.ContainsKey(m.Value))
                    throw new InvalidOperationException("Falta el parámetro " + m.Value);
                AgregarParametro(cmd, m.Value, valores[m.Value]);
            }
        }
        return cmd;
    }

    static void AgregarParametro(DbCommand cmd, string nombre, object? valor)
    {
        DbParameter p = cmd.CreateParameter();
        p.ParameterName = nombre;
        p.Value = valor ?? DBNull.Value;

        // Evita que OleDb/ODBC trunquen los decimales (MONEY)
        if (valor is decimal)
        {
            var dp = (IDbDataParameter)p;
            dp.Precision = 19;
            dp.Scale = 4;
        }
        cmd.Parameters.Add(p);
    }

    static int NoQuery(string sql, params object?[] kv)
    {
        using DbCommand cmd = Cmd(sql, kv);
        return cmd.ExecuteNonQuery();
    }

    static object? Escalar(string sql, params object?[] kv)
    {
        using DbCommand cmd = Cmd(sql, kv);
        object? o = cmd.ExecuteScalar();
        return o == DBNull.Value ? null : o;
    }

    static void EnTransaccion(Action trabajo)
    {
        tx = con.BeginTransaction();
        try
        {
            trabajo();
            tx.Commit();
        }
        catch
        {
            // Si un trigger ya hizo ROLLBACK, este Rollback puede fallar: se ignora
            try { tx.Rollback(); } catch { }
            throw;
        }
        finally
        {
            tx.Dispose();
            tx = null;
        }
    }

    // Ejecuta una consulta e imprime el resultado como tabla. Devuelve el número de filas.
    static int Tabla(string sql, params object?[] kv)
    {
        var filas = new List<string[]>();
        string[] cols;

        using (DbCommand cmd = Cmd(sql, kv))
        using (DbDataReader r = cmd.ExecuteReader())
        {
            int n = r.FieldCount;
            cols = new string[n];
            for (int i = 0; i < n; i++) cols[i] = r.GetName(i);

            while (r.Read())
            {
                var f = new string[n];
                for (int i = 0; i < n; i++) f[i] = Fmt(r.GetValue(i));
                filas.Add(f);
            }
        }

        if (filas.Count == 0)
        {
            Color(ConsoleColor.Yellow, "  (sin registros)");
            return 0;
        }

        int[] ancho = new int[cols.Length];
        for (int i = 0; i < cols.Length; i++)
        {
            ancho[i] = cols[i].Length;
            foreach (var f in filas) ancho[i] = Math.Max(ancho[i], f[i].Length);
            ancho[i] = Math.Min(ancho[i], 30);
        }

        var sb = new StringBuilder("  ");
        for (int i = 0; i < cols.Length; i++) sb.Append(Ajusta(cols[i], ancho[i])).Append("  ");
        Console.WriteLine(sb.ToString());

        sb = new StringBuilder("  ");
        for (int i = 0; i < cols.Length; i++) sb.Append(new string('-', ancho[i])).Append("  ");
        Console.WriteLine(sb.ToString());

        foreach (var f in filas)
        {
            sb = new StringBuilder("  ");
            for (int i = 0; i < cols.Length; i++) sb.Append(Ajusta(f[i], ancho[i])).Append("  ");
            Console.WriteLine(sb.ToString());
        }

        Console.WriteLine($"  ({filas.Count} {(filas.Count == 1 ? "fila" : "filas")})");
        return filas.Count;
    }

    static string Ajusta(string s, int ancho)
    {
        if (s.Length > ancho) s = s.Substring(0, ancho - 1) + "…";
        return s.PadRight(ancho);
    }

    static string Fmt(object? o)
    {
        if (o == null || o == DBNull.Value) return "-";
        if (o is DateTime d) return d.ToString("yyyy-MM-dd HH:mm");
        if (o is decimal m) return m.ToString("#,##0.00", CultureInfo.InvariantCulture);
        if (o is bool b) return b ? "SI" : "NO";
        return Convert.ToString(o, CultureInfo.InvariantCulture) ?? "";
    }

    // =================================================================
    //  ENTRADA DE DATOS (escribir /c cancela la operación)
    // =================================================================
    static string Leer(string prompt)
    {
        Console.Write("  " + prompt + ": ");
        string? s = Console.ReadLine();
        if (s == null) throw new OperationCanceledException();
        s = s.Trim();
        if (s.Equals("/c", StringComparison.OrdinalIgnoreCase)) throw new OperationCanceledException();
        return s;
    }

    static string LeerTexto(string prompt, int max, bool requerido = true)
    {
        while (true)
        {
            string s = Leer(prompt);
            if (s == "")
            {
                if (!requerido) return "";
                Color(ConsoleColor.Yellow, "  Este dato es obligatorio.");
                continue;
            }
            if (s.Length > max)
            {
                Color(ConsoleColor.Yellow, $"  Máximo {max} caracteres.");
                continue;
            }
            return s;
        }
    }

    static int LeerInt(string prompt)
    {
        while (true)
        {
            if (int.TryParse(Leer(prompt), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)) return v;
            Color(ConsoleColor.Yellow, "  Escribe un número entero.");
        }
    }

    static decimal LeerDecimal(string prompt, decimal def)
    {
        while (true)
        {
            string s = Leer(prompt);
            if (s == "") return def;
            if (decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal v) && v >= 0) return v;
            Color(ConsoleColor.Yellow, "  Escribe un número positivo (usa punto decimal).");
        }
    }

    static readonly string[] FormatosFecha = { "yyyy-MM-dd", "yyyy-MM-dd HH:mm", "dd/MM/yyyy", "dd/MM/yyyy HH:mm" };

    static DateTime LeerFecha(string prompt, DateTime? def)
    {
        while (true)
        {
            string s = Leer(prompt);
            if (s == "" && def.HasValue) return def.Value;
            if (DateTime.TryParseExact(s, FormatosFecha, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime d))
                return d;
            Color(ConsoleColor.Yellow, "  Formato válido: aaaa-mm-dd");
        }
    }

    static string LeerGenero()
    {
        while (true)
        {
            string g = Leer("Género (F/M)").ToUpper();
            if (g == "F" || g == "M") return g;
            Color(ConsoleColor.Yellow, "  Escribe F o M.");
        }
    }

    static bool Confirmar(string pregunta)
    {
        string r = Leer(pregunta + " (S/N)").ToUpper();
        return r == "S";
    }

    // =================================================================
    //  UTILIDADES DE PANTALLA
    // =================================================================
    static void Titulo(string t)
    {
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine("  " + new string('=', 50));
        Console.WriteLine("  " + t);
        Console.WriteLine("  " + new string('=', 50));
        Console.ResetColor();
        Console.WriteLine();
    }

    static void Subtitulo(string t)
    {
        Console.WriteLine();
        Color(ConsoleColor.Cyan, "  » " + t);
    }

    static void Color(ConsoleColor c, string texto)
    {
        Console.ForegroundColor = c;
        Console.WriteLine(texto);
        Console.ResetColor();
    }

    static void Pausa()
    {
        Console.WriteLine();
        Console.Write("  Presiona Enter para continuar...");
        Console.ReadLine();
    }
}
