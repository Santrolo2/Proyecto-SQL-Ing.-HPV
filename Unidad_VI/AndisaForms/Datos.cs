using Microsoft.Data.SqlClient;
using System.Globalization;

sealed class Datos : IDisposable
{
    SqlConnection? connection;
    public void Dispose()
    {
        connection?.Dispose();
        connection = null;
    }

    List<Dictionary<string,object?>> Query(string sql, params (string name, object value)[] args)
    {
        using var cmd = new SqlCommand(sql, connection);
        foreach (var (name, value) in args) cmd.Parameters.AddWithValue("@"+name, value);
        using var reader = cmd.ExecuteReader();
        var rows = new List<Dictionary<string,object?>>();
        while (reader.Read())
        {
            var row = new Dictionary<string,object?>();
            for (int i=0; i<reader.FieldCount; i++)
                row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            rows.Add(row);
        }
        return rows;
    }

    object Login(Dictionary<string,string> p)
    {
        Dispose();
        var cs = new SqlConnectionStringBuilder {
            DataSource = p["server"].Trim(), InitialCatalog = "ANDISA",
            IntegratedSecurity = p["auth"] == "windows", Pooling = false, ConnectTimeout = 8,
            TrustServerCertificate = p["server"].StartsWith(@"(localdb)\", StringComparison.OrdinalIgnoreCase)
        };
        if (!cs.IntegratedSecurity) { cs.UserID = p["user"]; cs.Password = p["password"]; }
        connection = new(cs.ConnectionString);
        try
        {
            connection.Open();
            var rights = Query("""
                SELECT SUSER_SNAME() cuenta,
                HAS_PERMS_BY_NAME('dbo.clientes','OBJECT','SELECT','clave','COLUMN') catalogo,
                HAS_PERMS_BY_NAME('dbo.clientes','OBJECT','SELECT','licencia','COLUMN') completo,
                HAS_PERMS_BY_NAME('dbo.clientes','OBJECT','INSERT') alta,
                HAS_PERMS_BY_NAME('dbo.clientes','OBJECT','UPDATE') cambio,
                HAS_PERMS_BY_NAME('dbo.clientes','OBJECT','DELETE') baja,
                HAS_PERMS_BY_NAME('dbo.REGISTRAR_RENTA','OBJECT','EXECUTE') renta,
                HAS_PERMS_BY_NAME('dbo.mantenimientos','OBJECT','INSERT') taller,
                HAS_PERMS_BY_NAME('dbo.vcontratos','OBJECT','SELECT') reporte
                """)[0];
            if (!new[]{"catalogo","renta","taller","reporte"}.Any(k => Equals(rights[k],1)))
                throw new InvalidOperationException("La cuenta no tiene módulos habilitados en ANDISA.");
            return rights;
        }
        catch { Dispose(); throw; }
    }

    public object? Run(string action, Dictionary<string,string> p)
    {
        if (action == "login") return Login(p);
        if (action == "logout") { Dispose(); return null; }
        if (connection == null) throw new InvalidOperationException("Inicia sesión.");
        DateTime Date(string key) => DateTime.ParseExact(p[key],"yyyy-MM-dd",CultureInfo.InvariantCulture);
        decimal Amount(string key)
        {
            decimal value = decimal.Parse(p[key],CultureInfo.InvariantCulture);
            if (value < 0 || decimal.Round(value,2)!=value) throw new ArgumentException("Importe inválido.");
            return value;
        }
        switch(action)
        {
            case "clients":
                return Query(p["detail"]=="1" ?
                    "SELECT clave, nombre, appaterno, apmaterno, nomcompleto, fechanac, edad, genero, licencia, domicilio, telefono, email FROM dbo.clientes ORDER BY clave DESC" :
                    "SELECT clave, nomcompleto FROM dbo.clientes ORDER BY clave DESC");
            case "add":
            case "edit":
                var birth = Date("fechanac");
                if (birth > DateTime.Today.AddYears(-18)) throw new ArgumentException("El cliente debe tener al menos 18 años.");
                Query(action=="add" ? """
                    INSERT dbo.clientes(nombre,appaterno,apmaterno,fechanac,genero,licencia,domicilio,telefono,email)
                    VALUES(@n,@a,@b,@f,@g,@l,@d,@t,NULLIF(@e,''))
                    """ : """
                    UPDATE dbo.clientes SET nombre=@n,appaterno=@a,apmaterno=@b,fechanac=@f,
                    genero=@g,licencia=@l,domicilio=@d,telefono=@t,email=NULLIF(@e,'') WHERE clave=@id;
                    IF @@ROWCOUNT=0 THROW 50001,'Cliente inexistente',1;
                    """, ("id",action=="add"?0:int.Parse(p["clave"])), ("n",p["nombre"]), ("a",p["appaterno"]),
                    ("b",p["apmaterno"]),("f",birth),("g",p["genero"]),("l",p["licencia"]),
                    ("d",p["domicilio"]),("t",p["telefono"]),("e",p["email"]));
                return "Cliente guardado.";
            case "delete":
                Query("DELETE dbo.clientes WHERE clave=@id; IF @@ROWCOUNT=0 THROW 50001,'Cliente inexistente',1;",("id",int.Parse(p["clave"])));
                return "Cliente eliminado.";
            case "options":
                return new {
                    clients = Query("SELECT clave id,nomcompleto label FROM dbo.clientes ORDER BY label"),
                    staff = Query("SELECT clave id,nomcompleto label FROM dbo.empleados WHERE activo=1 ORDER BY label"),
                    cars = Query("""
                        SELECT v.numeco id, CONCAT(v.numeco,' · ',marca,' ',modelo,' · ',s.descrip) label,c.tarifa_dia tarifa
                        FROM dbo.vehiculos v JOIN dbo.vehiculo_estado e ON e.numeco=v.numeco
                        JOIN dbo.categorias_vehiculo c ON v.idcat=c.idcat JOIN dbo.sucursales s ON v.numsuc=s.numsuc
                        WHERE e.estatus='D' ORDER BY v.numeco
                        """)
                };
            case "rent":
                Query("""
                    DECLARE @s smallint=(SELECT numsuc FROM dbo.vehiculos WHERE numeco=@eco);
                    EXEC dbo.REGISTRAR_RENTA @cliente,@empleado,@s,@eco,@inicio,@fin,@pago;
                    """, ("cliente",int.Parse(p["cliente"])),("empleado",int.Parse(p["empleado"])),
                    ("eco",p["eco"]),("inicio",Date("inicio")),("fin",Date("fin")),("pago",Amount("pago")));
                return "Renta registrada.";
            case "service":
                return new {
                    cars = Query("SELECT numeco id, CONCAT(numeco,' · ',marca,' ',modelo) label FROM dbo.vehiculos"),
                    rows = Query("SELECT idmanto,numeco,fechaini,descripcion,costo FROM dbo.mantenimientos ORDER BY idmanto DESC")
                };
            case "maintain":
                Query("INSERT dbo.mantenimientos(numeco,descripcion,costo) VALUES(@eco,@desc,@costo)",
                    ("eco",p["eco"]),("desc",p["descripcion"]),("costo",Amount("costo")));
                return "Mantenimiento registrado.";
            case "report":
                return Query("""
                    SELECT m.nummov,m.fechamov,v.numcontrato,v.nomcliente,v.numeco,m.tipo_movimiento,m.monto,v.estatus_contrato
                    FROM dbo.vcontratos v CROSS APPLY dbo.REPOMOVCONTRATO(v.numcontrato) m
                    WHERE m.fechamov >= @desde AND m.fechamov < DATEADD(day,1,@hasta)
                    AND (@tipo='' OR m.tipo_movimiento=@tipo)
                    AND (@texto='' OR CHARINDEX(@texto,CONCAT(v.nomcliente,' ',v.numeco,' ',v.numcontrato))>0)
                    ORDER BY m.fechamov DESC,m.nummov DESC
                    """, ("desde",p["desde"]==""?new DateTime(1900,1,1):Date("desde")),
                    ("hasta",p["hasta"]==""?new DateTime(2079,6,6):Date("hasta")),("tipo",p["tipo"]),("texto",p["texto"]));
            default: throw new ArgumentException("Acción desconocida.");
        }
    }
}
