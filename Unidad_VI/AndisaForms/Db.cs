using System.Data;
using System.Data.Common;
using System.Data.Odbc;
using System.Data.OleDb;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace AndisaForms;

public enum Medio { SqlClient = 1, OleDb = 2, Odbc = 3 }

/// <summary>Acceso a datos igual que en la consola: funciona con SqlClient, OleDb y ODBC.</summary>
public static class Db
{
    public static DbConnection Con = null!;
    public static DbTransaction? Tx;
    public static Medio Medio;
    public static string Detalle = "";
    public static string Servidor = "";
    public static string UsuarioActual = "";

    // ---------------- Conexión ----------------
    static List<(string Nombre, string Cadena)> Candidatos(Medio m, string servidor, bool win, string usr, string pwd)
    {
        var l = new List<(string, string)>();
        if (m == Medio.SqlClient)
        {
            string auth = win ? "Integrated Security=SSPI;" : $"User Id={usr};Password='{pwd}';";
            l.Add(("Microsoft.Data.SqlClient",
                   $"Server={servidor};Database=ANDISA;{auth}TrustServerCertificate=True;Connect Timeout=8;"));
        }
        else if (m == Medio.OleDb)
        {
            string auth = win ? "Integrated Security=SSPI;" : $"User ID={usr};Password=\"{pwd}\";";
            string baseCs = $"Data Source={servidor};Initial Catalog=ANDISA;{auth}Connect Timeout=8;";
            l.Add(("MSOLEDBSQL19", "Provider=MSOLEDBSQL19;" + baseCs + "Use Encryption for Data=Optional;"));
            l.Add(("MSOLEDBSQL", "Provider=MSOLEDBSQL;" + baseCs));
            l.Add(("SQLOLEDB (heredado)", "Provider=SQLOLEDB;" + baseCs));
        }
        else
        {
            string auth = win ? "Trusted_Connection=Yes;" : $"Uid={usr};Pwd={{{pwd}}};";
            string baseCs = $"Server={servidor};Database=ANDISA;{auth}";
            l.Add(("ODBC Driver 18 for SQL Server", "Driver={ODBC Driver 18 for SQL Server};" + baseCs + "TrustServerCertificate=Yes;"));
            l.Add(("ODBC Driver 17 for SQL Server", "Driver={ODBC Driver 17 for SQL Server};" + baseCs + "TrustServerCertificate=Yes;"));
            l.Add(("SQL Server (heredado)", "Driver={SQL Server};" + baseCs));
        }
        return l;
    }

    static DbConnection Crear(Medio m, string cadena) => m switch
    {
        Medio.SqlClient => new SqlConnection(cadena),
        Medio.OleDb => new OleDbConnection(cadena),
        _ => new OdbcConnection(cadena)
    };

    public static bool Conectar(Medio m, string servidor, bool win, string usr, string pwd, out string errores)
    {
        var sb = new StringBuilder();
        foreach (var c in Candidatos(m, servidor, win, usr, pwd))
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
                Con = nueva;
                Medio = m;
                Detalle = c.Nombre;
                Servidor = servidor;
                UsuarioActual = win ? "Windows" : usr;
                errores = "";
                return true;
            }
            catch (Exception ex)
            {
                sb.AppendLine("• " + c.Nombre + ": " + ex.Message.Replace("\r", " ").Replace("\n", " "));
                nueva?.Dispose();
            }
        }
        errores = sb.ToString();
        return false;
    }

    public static void Desconectar()
    {
        try { Con?.Close(); } catch { }
        Con?.Dispose();
    }

    // ---------------- Comandos ----------------
    // Parámetros como pares: "@NOMBRE", valor, ...
    // OleDb/ODBC solo aceptan marcadores posicionales (?): se transforma el SQL.
    static DbCommand Cmd(string sql, object?[] kv)
    {
        DbCommand cmd = Con.CreateCommand();
        cmd.Transaction = Tx;

        var valores = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i + 1 < kv.Length; i += 2)
            valores[(string)kv[i]!] = kv[i + 1];

        if (Medio == Medio.SqlClient)
        {
            cmd.CommandText = sql;
            foreach (var p in valores) AgregarParametro(cmd, p.Key, p.Value);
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
        if (valor is decimal)
        {
            var dp = (IDbDataParameter)p;
            dp.Precision = 19;
            dp.Scale = 4;
        }
        cmd.Parameters.Add(p);
    }

    public static int NoQuery(string sql, params object?[] kv)
    {
        using DbCommand cmd = Cmd(sql, kv);
        return cmd.ExecuteNonQuery();
    }

    public static object? Escalar(string sql, params object?[] kv)
    {
        using DbCommand cmd = Cmd(sql, kv);
        object? o = cmd.ExecuteScalar();
        return o == DBNull.Value ? null : o;
    }

    public static DataTable Tabla(string sql, params object?[] kv)
    {
        using DbCommand cmd = Cmd(sql, kv);
        using DbDataReader r = cmd.ExecuteReader();
        var dt = new DataTable();
        dt.Load(r);
        return dt;
    }

    public static void EnTransaccion(Action trabajo)
    {
        Tx = Con.BeginTransaction();
        try
        {
            trabajo();
            Tx.Commit();
        }
        catch
        {
            try { Tx.Rollback(); } catch { }
            throw;
        }
        finally
        {
            Tx.Dispose();
            Tx = null;
        }
    }

    // ---------------- Consultas ----------------
    public const string SqlVehiculos =
        "SELECT v.numeco, v.marca, v.modelo, v.anio, v.placas, cat.nombre_cat AS categoria, " +
        "       s.descrip AS sucursal, " +
        "       CASE ve.estatus WHEN 'D' THEN 'DISPONIBLE' WHEN 'R' THEN 'RENTADO' WHEN 'M' THEN 'MANTENIMIENTO' END AS estatus, " +
        "       ve.saldo_pendiente " +
        "FROM vehiculos v " +
        "JOIN categorias_vehiculo cat ON cat.idcat = v.idcat " +
        "JOIN sucursales s ON s.numsuc = v.numsuc " +
        "JOIN vehiculo_estado ve ON ve.numeco = v.numeco " +
        "ORDER BY v.numeco";

    public const string SqlClientes =
        "SELECT clave, nomcompleto, edad, genero, licencia, telefono, email FROM clientes ORDER BY clave";

    public const string SqlMantenimientos =
        "SELECT m.idmanto, m.numeco, v.marca, v.modelo, m.fechaini, m.fechafin, m.descripcion, m.costo, " +
        "       CASE WHEN m.fechafin IS NULL THEN 'EN CURSO' ELSE 'CERRADO' END AS estado " +
        "FROM mantenimientos m JOIN vehiculos v ON v.numeco = m.numeco ORDER BY m.idmanto";

    public const string SqlContratos =
        "SELECT numcontrato, fechaini, fechafin, estatus_contrato AS est, nomcliente, numeco, marca, modelo, " +
        "tarifa_dia, saldo_pendiente FROM vcontratos ORDER BY numcontrato";

    // ---------------- Altas ----------------
    public static int AltaCliente(string ap, string am, string nom, DateTime nac, string gen, string lic,
                                  string dom, string tel, string? mail)
    {
        object? id = Escalar(
            "INSERT INTO clientes (appaterno, apmaterno, nombre, fechanac, genero, licencia, domicilio, telefono, email) " +
            "VALUES (@AP, @AM, @NOM, @NAC, @GEN, @LIC, @DOM, @TEL, @MAIL); " +
            "SELECT CAST(SCOPE_IDENTITY() AS INT)",
            "@AP", ap, "@AM", am, "@NOM", nom, "@NAC", nac, "@GEN", gen, "@LIC", lic,
            "@DOM", dom, "@TEL", tel, "@MAIL", mail);
        return Convert.ToInt32(id);
    }

    public static void AltaVehiculo(string eco, int suc, int cat, string marca, string modelo, int anio, string placas)
    {
        NoQuery("INSERT INTO vehiculos (numeco, numsuc, idcat, marca, modelo, anio, placas) " +
                "VALUES (@ECO, @SUC, @CAT, @MARCA, @MODELO, @ANIO, @PLACAS)",
                "@ECO", eco, "@SUC", suc, "@CAT", cat, "@MARCA", marca, "@MODELO", modelo,
                "@ANIO", anio, "@PLACAS", placas);
    }

    public static int AltaMantenimiento(string eco, string desc, decimal costo)
    {
        return Convert.ToInt32(Escalar(
            "EXEC dbo.REGISTRAR_MANTENIMIENTO @E, @D, @C",
            "@E", eco, "@D", desc, "@C", costo));
    }

    // ---------------- Bajas ----------------
    public static int BajaCliente(int clave) =>
        NoQuery("DELETE FROM clientes WHERE clave = @C", "@C", clave);

    // vehiculo_estado se borra solo (ON DELETE CASCADE)
    public static int BajaVehiculo(string eco) =>
        NoQuery("DELETE FROM vehiculos WHERE numeco = @E", "@E", eco);

    public static void BajaMantenimiento(int id)
    {
        EnTransaccion(() =>
        {
            object? ecoAbierto = Escalar("SELECT numeco FROM mantenimientos WHERE idmanto = @I AND fechafin IS NULL", "@I", id);
            int filas = NoQuery("DELETE FROM mantenimientos WHERE idmanto = @I", "@I", id);
            if (filas == 0) throw new Exception("No existe un mantenimiento con ese id.");
            if (ecoAbierto != null)
                NoQuery("UPDATE vehiculo_estado SET estatus = 'D' WHERE numeco = @E AND estatus = 'M'",
                        "@E", Convert.ToString(ecoAbierto) ?? "");
        });
    }
}
