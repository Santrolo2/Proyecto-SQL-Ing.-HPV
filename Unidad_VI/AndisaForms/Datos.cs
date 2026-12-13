using System.Data.Common;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using System.Globalization;

sealed class Datos : IDisposable
{
    DbConnection? connection;
    Dictionary<string,bool> permisos = new();
    public void Dispose()
    {
        connection?.Dispose();
        connection = null;
        permisos.Clear();
    }

    List<Dictionary<string,object?>> Query(string sql, params (string name, object value)[] args)
    {
        using var cmd = connection!.CreateCommand();
        // ODBC y OLE DB enlazan cada aparición de un parámetro por posición.
        var valores = args.ToDictionary(a => a.name, a => a.value);
        cmd.CommandText = Regex.Replace(sql, @"(?<!@)@(\w+)", match =>
        {
            if (!valores.TryGetValue(match.Groups[1].Value, out var value)) return match.Value;
            var parameter = cmd.CreateParameter();
            parameter.ParameterName = "@p" + cmd.Parameters.Count;
            parameter.Value = value;
            if (value is decimal) { parameter.Precision = 19; parameter.Scale = 2; }
            cmd.Parameters.Add(parameter);
            return cmd is SqlCommand ? parameter.ParameterName : "?";
        });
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
        connection = p["auth"] switch {
            "guardada" => CuentaLocal.Abrir(p["perfil"]),
            "windows" => Acceso.Conectar(p["provider"],p["server"],p["instance"],p["database"],null,null),
            "sql" => Acceso.Conectar(p["provider"],p["server"],p["instance"],p["database"],p["user"],p["password"]),
            _ => throw new ArgumentException("Elige una autenticación.")
        };
        try
        {
            permisos = Acceso.Permisos(connection, out var cuenta);
            if (p["auth"]=="guardada" && cuenta!=p["perfil"])
                throw new UnauthorizedAccessException("SQL Server devolvió una cuenta distinta de la seleccionada.");
            return new { cuenta, permisos, baseDatos=connection.Database };
        }
        catch { Dispose(); throw; }
    }

    public void Autorizar(string action)
    {
        if (connection == null) throw new InvalidOperationException("Inicia sesión.");
        string permiso = action switch {
            "clients" => "catalogo", "add" => "alta", "edit" => "cambio", "delete" => "baja",
            "options" or "rent" => "renta", "service" => "taller", "maintain" => "abrir",
            "finish" => "cerrar", "report" or "export" => "reporte", "audit" => "bitacora",
            "inventory" => "inventario", _ => throw new ArgumentException("Acción desconocida.")
        };
        if (!permisos[permiso]) throw new UnauthorizedAccessException("Acción no disponible para esta cuenta.");
    }

    public object? Run(string action, Dictionary<string,string> p)
    {
        if (action == "login") return Login(p);
        if (action == "logout") { Dispose(); return null; }
        Autorizar(action);
        DateTime Date(string key) => DateTime.ParseExact(p[key],"yyyy-MM-dd",CultureInfo.InvariantCulture);
        decimal Amount(string key)
        {
            decimal value = decimal.Parse(p[key],CultureInfo.InvariantCulture);
            if (value < 0 || decimal.Round(value,2)!=value) throw new ArgumentException("Importe inválido.");
            return value;
        }
        switch(action)
        {
            case "inventory":
                return Query("SELECT numeco, marca, modelo FROM dbo.vehiculos ORDER BY numeco");
            case "audit":
                return Query("SELECT TOP (10) fecha_reg, tabla_afectada, accion, referencia FROM dbo.auditoria_cambios ORDER BY idaudit DESC");
            case "clients":
                if (!permisos["detalle"]) return Query("SELECT clave, nomcompleto FROM dbo.clientes ORDER BY clave DESC");
                return Query("SELECT clave, nombre, appaterno, apmaterno, nomcompleto, fechanac, edad, genero, licencia, domicilio, telefono, email FROM dbo.clientes ORDER BY clave DESC");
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
                    clients = Query("SELECT clave id, CONCAT(clave,' · ',nomcompleto) label FROM dbo.clientes ORDER BY clave"),
                    staff = Query("SELECT clave id, CONCAT(clave,' · ',nomcompleto) label FROM dbo.empleados WHERE activo=1 ORDER BY clave"),
                    branches = Query("SELECT numsuc id, CONCAT(numsuc,' · ',descrip) label FROM dbo.sucursales ORDER BY numsuc"),
                    cars = Query("""
                        SELECT v.numeco id, v.numsuc, CONCAT(v.numeco,' · ',marca,' ',modelo,' · ',s.descrip) label,c.tarifa_dia tarifa
                        FROM dbo.vehiculos v JOIN dbo.vehiculo_estado e ON e.numeco=v.numeco
                        JOIN dbo.categorias_vehiculo c ON v.idcat=c.idcat JOIN dbo.sucursales s ON v.numsuc=s.numsuc
                        WHERE e.estatus='D' ORDER BY v.numeco
                        """)
                };
            case "rent":
                Query("""
                    EXEC dbo.REGISTRAR_RENTA @cliente,@empleado,@s,@eco,@inicio,@fin,@pago;
                    """, ("s",short.Parse(p["sucursal"])), ("cliente",int.Parse(p["cliente"])),("empleado",int.Parse(p["empleado"])),
                    ("eco",p["eco"]),("inicio",Date("inicio")),("fin",Date("fin")),("pago",Amount("pago")));
                return "Renta registrada.";
            case "service":
                return new {
                    cars = permisos["abrir"] ? Query("SELECT numeco id, CONCAT(numeco,' · ',marca,' ',modelo) label FROM dbo.vehiculos ORDER BY numeco") : [],
                    rows = Query("SELECT idmanto,numeco,fechaini,fechafin,descripcion,costo FROM dbo.mantenimientos ORDER BY idmanto DESC")
                };
            case "maintain":
                string description = p["descripcion"].Trim();
                if (description.Length is < 1 or > 80) throw new ArgumentException("Escribe de 1 a 80 caracteres.");
                var result = Query("""
                    SET NOCOUNT ON;
                    INSERT dbo.mantenimientos(numeco,descripcion) VALUES(@eco,@desc);
                    SELECT CAST(SCOPE_IDENTITY() AS int) AS idmanto;
                    SET NOCOUNT OFF;
                    """, ("eco",p["eco"]),("desc",description));
                return $"Mantenimiento #{result[0]["idmanto"]} registrado.";
            case "finish":
                var updated = Query("""
                    SET NOCOUNT ON;
                    UPDATE dbo.mantenimientos SET fechafin=GETDATE(),costo=@costo
                    WHERE idmanto=@id AND fechafin IS NULL;
                    SELECT @@ROWCOUNT AS afectadas;
                    SET NOCOUNT OFF;
                    """, ("costo",Amount("costo")),("id",int.Parse(p["folio"])));
                if (Convert.ToInt32(updated[0]["afectadas"]) != 1)
                    throw new InvalidOperationException("El folio no existe o ya está cerrado.");
                return $"Mantenimiento #{p["folio"]} finalizado.";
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
