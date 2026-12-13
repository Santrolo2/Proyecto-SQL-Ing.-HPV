using System.Data.Common;
using System.Data.Odbc;
using System.Data.OleDb;
using System.Diagnostics;
using Microsoft.Data.SqlClient;

static class Acceso
{
    // SQLOLEDB necesita el canal que LocalDB asigna al iniciar la instancia.
    static string CanalLocal(string instancia)
    {
        var inicio = new ProcessStartInfo("SqlLocalDB") { CreateNoWindow = true, RedirectStandardOutput = true, UseShellExecute = false };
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

    public static DbConnection Conectar(string tipo, string servidor, string instancia,
        string baseDatos, string? usuario, string? clave)
    {
        bool windows = usuario is null;
        if (!windows && (string.IsNullOrWhiteSpace(usuario) || string.IsNullOrEmpty(clave)))
            throw new ArgumentException("Indica usuario y contraseña de SQL Server.");
        if (string.IsNullOrWhiteSpace(baseDatos) || string.IsNullOrWhiteSpace(servidor))
            throw new ArgumentException("Indica servidor y base de datos.");
        bool local = servidor.Equals("(localdb)", StringComparison.OrdinalIgnoreCase);
        if (local && instancia == "") instancia = "MSSQLLocalDB";
        string origen = instancia == "" ? servidor : servidor + "\\" + instancia;
        DbConnection conexion;
        if (tipo == "1")
        {
            var datos = new OdbcConnectionStringBuilder();
            if (servidor.StartsWith("DSN=", StringComparison.OrdinalIgnoreCase))
                datos.Dsn = servidor[4..];
            else
            {
                datos.Driver = "ODBC Driver 17 for SQL Server";
                datos["Server"] = origen;
            }
            datos["Database"] = baseDatos;
            datos["Trusted_Connection"] = windows ? "Yes" : "No";
            if (!windows) { datos["UID"] = usuario; datos["PWD"] = clave; }
            conexion = new OdbcConnection(datos.ConnectionString);
        }
        else if (tipo == "2")
        {
            var datos = new OleDbConnectionStringBuilder {
                Provider = "SQLOLEDB", DataSource = local ? CanalLocal(instancia) : origen
            };
            datos["Initial Catalog"] = baseDatos;
            if (windows) datos["Integrated Security"] = "SSPI";
            else { datos["User ID"] = usuario; datos["Password"] = clave; }
            conexion = new OleDbConnection(datos.ConnectionString);
        }
        else if (tipo == "3")
        {
            var datos = new SqlConnectionStringBuilder {
                DataSource = origen, InitialCatalog = baseDatos, IntegratedSecurity = windows,
                TrustServerCertificate = local, Pooling = false, ConnectTimeout = 10
            };
            if (!windows) { datos.UserID = usuario; datos.Password = clave; }
            conexion = new SqlConnection(datos.ConnectionString);
        }
        else throw new ArgumentException("Proveedor desconocido.");
        try
        {
            conexion.Open();
            return conexion;
        }
        catch { conexion.Dispose(); throw; }
    }

    public static Dictionary<string,bool> Permisos(DbConnection conexion, out string cuenta)
    {
        using var cmd = conexion.CreateCommand();
        cmd.CommandText = """
            SELECT ORIGINAL_LOGIN() cuenta,
              HAS_PERMS_BY_NAME('dbo.clientes','OBJECT','SELECT','clave','COLUMN') catalogo,
              HAS_PERMS_BY_NAME('dbo.clientes','OBJECT','SELECT','licencia','COLUMN') detalle,
              HAS_PERMS_BY_NAME('dbo.clientes','OBJECT','INSERT') alta,
              HAS_PERMS_BY_NAME('dbo.clientes','OBJECT','UPDATE') cambio,
              HAS_PERMS_BY_NAME('dbo.clientes','OBJECT','DELETE') baja,
              HAS_PERMS_BY_NAME('dbo.vehiculos','OBJECT','SELECT') inventario,
              HAS_PERMS_BY_NAME('dbo.REGISTRAR_RENTA','OBJECT','EXECUTE') renta,
              HAS_PERMS_BY_NAME('dbo.mantenimientos','OBJECT','SELECT') taller,
              HAS_PERMS_BY_NAME('dbo.mantenimientos','OBJECT','INSERT') abrir,
              HAS_PERMS_BY_NAME('dbo.mantenimientos','OBJECT','UPDATE','fechafin','COLUMN') cerrar,
              HAS_PERMS_BY_NAME('dbo.mantenimientos','OBJECT','UPDATE','costo','COLUMN') costo,
              HAS_PERMS_BY_NAME('dbo.auditoria_cambios','OBJECT','SELECT') bitacora,
              HAS_PERMS_BY_NAME('dbo.vcontratos','OBJECT','SELECT') reporte,
              HAS_PERMS_BY_NAME('dbo.REPOMOVCONTRATO','OBJECT','SELECT') movimientos
            """;
        using var row = cmd.ExecuteReader();
        row.Read();
        cuenta = row.GetString(0);
        var permisos = new Dictionary<string,bool>();
        for (int i=1; i<row.FieldCount; i++)
            permisos[row.GetName(i)] = !row.IsDBNull(i) && Convert.ToInt32(row[i]) == 1;
        permisos["cerrar"] &= permisos["costo"] && permisos["taller"];
        permisos["abrir"] &= permisos["taller"] && permisos["inventario"];
        permisos["reporte"] &= permisos["movimientos"];
        if (!new[]{"catalogo","inventario","renta","taller","bitacora","reporte"}.Any(k=>permisos[k]))
            throw new UnauthorizedAccessException("La cuenta no tiene módulos disponibles en esta base de datos.");
        return permisos;
    }
}
