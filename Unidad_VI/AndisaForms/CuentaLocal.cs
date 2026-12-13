using System.Security;
using System.Security.Cryptography;
using System.Xml.Linq;
using Microsoft.Data.SqlClient;

static class CuentaLocal
{
    // Credenciales de Instalar-Accesos.ps1. El destino nunca procede del formulario.
    const string Destino = @"Server=(localdb)\MSSQLLocalDB;Database=ANDISA;TrustServerCertificate=True;Pooling=False;Connect Timeout=15";

    public static SqlConnection Abrir(string usuario)
    {
        if (usuario is not ("andisa_mostrador" or "andisa_flota" or "andisa_auditoria"))
            throw new ArgumentException("Selecciona una cuenta de ANDISA.");
        var ruta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ANDISA", "MSSQLLocalDB", usuario + ".xml");
        if (!File.Exists(ruta))
            throw new InvalidOperationException("Este perfil de Windows no tiene esa cuenta guardada. Elige SQL Server para escribir tu contraseña.");
        var xml = XElement.Load(ruta);
        XNamespace ns = "http://schemas.microsoft.com/powershell/2004/04";
        var props = xml.Element(ns+"Obj")?.Element(ns+"Props");
        if (props?.Element(ns+"S")?.Value != usuario || props.Element(ns+"SS") is not XElement secreto)
            throw new InvalidDataException("La credencial guardada no corresponde al usuario seleccionado.");
        using var clave = new SecureString();
        byte[] bytes = ProtectedData.Unprotect(Convert.FromHexString(secreto.Value), null, DataProtectionScope.CurrentUser);
        try
        {
            // Export-Clixml guarda el texto en UTF-16LE protegido por Windows.
            for (int i=0; i<bytes.Length; i+=2)
                clave.AppendChar((char)(bytes[i] | bytes[i+1]<<8));
            clave.MakeReadOnly();
        }
        finally { CryptographicOperations.ZeroMemory(bytes); }
        var cn = new SqlConnection(Destino, new SqlCredential(usuario,clave));
        try { cn.Open(); return cn; }
        catch { cn.Dispose(); throw; }
    }
}
