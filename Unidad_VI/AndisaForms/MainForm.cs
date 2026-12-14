using System.Data;
using System.Globalization;

namespace AndisaForms;

public class MainForm : Form
{
    public bool CerrarSesion { get; private set; }

    sealed class Seccion
    {
        public string Titulo = "";
        public string Sql = "";
        public DataGridView Grid = null!;
        public Label Contador = null!;
        public Action? Alta;
        public Action? Baja;
    }

    readonly List<Seccion> secciones = new();
    readonly TabControl tabs = new() { Dock = DockStyle.Fill };
    readonly ToolStripStatusLabel lblStatus = new();

    public MainForm()
    {
        Text = "ANDISA - Renta de vehículos";
        Font = new Font("Segoe UI", 10f);
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1100, 640);
        MinimumSize = new Size(800, 500);

        // Menú superior
        var menu = new MenuStrip();
        var mSesion = new ToolStripMenuItem("Sesión");
        mSesion.DropDownItems.Add("Cerrar sesión", null, (_, _) => { CerrarSesion = true; Close(); });
        mSesion.DropDownItems.Add(new ToolStripSeparator());
        mSesion.DropDownItems.Add("Salir", null, (_, _) => { CerrarSesion = false; Close(); });
        menu.Items.Add(mSesion);

        // Barra de estado
        var status = new StatusStrip();
        status.Items.Add(lblStatus);
        lblStatus.Text = $"Conectado por {Db.Medio} ({Db.Detalle}) a {Db.Servidor}  ·  Usuario: {Db.UsuarioActual}";

        // Secciones (consultas, altas y bajas)
        Agregar("Clientes", Db.SqlClientes, AltaCliente, BajaCliente);
        Agregar("Vehículos", Db.SqlVehiculos, AltaVehiculo, BajaVehiculo);
        Agregar("Mantenimientos", Db.SqlMantenimientos, AltaMantenimiento, BajaMantenimiento);
        Agregar("Contratos de renta", Db.SqlContratos, null, null);

        Controls.Add(tabs);
        Controls.Add(status);
        Controls.Add(menu);
        MainMenuStrip = menu;

        tabs.SelectedIndexChanged += (_, _) => Refrescar(secciones[tabs.SelectedIndex]);
        Shown += (_, _) => Refrescar(secciones[0]);
    }

    // ---------------- Construcción de pestañas ----------------
    void Agregar(string titulo, string sql, Action? alta, Action? baja)
    {
        var s = new Seccion { Titulo = titulo, Sql = sql, Alta = alta, Baja = baja };

        s.Grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells,
            RowHeadersVisible = false,
            BackgroundColor = SystemColors.Window,
            BorderStyle = BorderStyle.None,
            EnableHeadersVisualStyles = true
        };
        s.Grid.DataBindingComplete += (_, _) => FormatearColumnas(s.Grid);

        var barra = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 48,
            Padding = new Padding(8, 8, 8, 4)
        };

        var btnActualizar = Boton("Actualizar", () => Refrescar(s));
        barra.Controls.Add(btnActualizar);
        if (alta != null) barra.Controls.Add(Boton("Registrar", () => Ejecutar(alta, s)));
        if (baja != null) barra.Controls.Add(Boton("Eliminar seleccionado", () => Ejecutar(baja, s)));

        s.Contador = new Label { AutoSize = true, Margin = new Padding(20, 8, 0, 0), ForeColor = Color.DimGray };
        barra.Controls.Add(s.Contador);

        var page = new TabPage(titulo) { Padding = new Padding(0) };
        page.Controls.Add(s.Grid);
        page.Controls.Add(barra);
        tabs.TabPages.Add(page);
        secciones.Add(s);
    }

    static Button Boton(string texto, Action click)
    {
        var b = new Button { Text = texto, AutoSize = true, Height = 32, Padding = new Padding(8, 0, 8, 0) };
        b.Click += (_, _) => click();
        return b;
    }

    static void FormatearColumnas(DataGridView g)
    {
        foreach (DataGridViewColumn c in g.Columns)
        {
            if (c.ValueType == typeof(DateTime)) c.DefaultCellStyle.Format = "yyyy-MM-dd HH:mm";
            else if (c.ValueType == typeof(decimal))
            {
                c.DefaultCellStyle.Format = "#,##0.00";
                c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
        }
    }

    // ---------------- Utilidades ----------------
    void Refrescar(Seccion s)
    {
        try
        {
            DataTable dt = Db.Tabla(s.Sql);
            s.Grid.DataSource = dt;
            s.Contador.Text = $"{dt.Rows.Count} {(dt.Rows.Count == 1 ? "fila" : "filas")}";
        }
        catch (Exception ex)
        {
            s.Grid.DataSource = null;
            s.Contador.Text = "";
            MostrarError(ex);
        }
    }

    // Ejecuta una acción con manejo uniforme de errores y refresca la pestaña
    void Ejecutar(Action a, Seccion s)
    {
        try
        {
            a();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            MostrarError(ex);
        }
        Refrescar(s);
    }

    void MostrarError(Exception ex) =>
        MessageBox.Show(this, ex.Message.Replace("\r", " ").Replace("\n", " "), "Error",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);

    void Info(string msg) =>
        MessageBox.Show(this, msg, "ANDISA", MessageBoxButtons.OK, MessageBoxIcon.Information);

    bool Confirmar(string msg) =>
        MessageBox.Show(this, msg, "Confirmar eliminación", MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

    object? Seleccionado(Seccion s, string columna)
    {
        if (s.Grid.CurrentRow == null)
            throw new Exception("Selecciona primero un registro de la tabla.");
        return s.Grid.CurrentRow.Cells[columna].Value;
    }

    Seccion Sec(string titulo) => secciones.First(x => x.Titulo == titulo);

    object?[] Capturar(string titulo, Campo[] campos)
    {
        using var f = new CapturaForm(titulo, campos);
        if (f.ShowDialog(this) != DialogResult.OK) throw new OperationCanceledException();
        return f.Valores;
    }

    // ---------------- ALTAS ----------------
    void AltaCliente()
    {
        var v = Capturar("Registrar cliente", new[]
        {
            new Campo { Etiqueta = "Apellido paterno", Max = 15, Mayusculas = true },
            new Campo { Etiqueta = "Apellido materno", Max = 15, Requerido = false, Mayusculas = true },
            new Campo { Etiqueta = "Nombre(s)", Max = 20, Mayusculas = true },
            new Campo { Etiqueta = "Fecha de nacimiento", Tipo = Tipo.Fecha },
            new Campo { Etiqueta = "Género", Tipo = Tipo.Lista, Items = new[] { new Item("F", "F - Femenino"), new Item("M", "M - Masculino") } },
            new Campo { Etiqueta = "Licencia", Max = 20, Mayusculas = true },
            new Campo { Etiqueta = "Domicilio", Max = 50, Mayusculas = true },
            new Campo { Etiqueta = "Teléfono", Max = 15, Requerido = false },
            new Campo { Etiqueta = "Email", Max = 30, Requerido = false },
        });

        string mail = (string)v[8]!;
        int id = Db.AltaCliente((string)v[0]!, (string)v[1]!, (string)v[2]!, (DateTime)v[3]!, (string)v[4]!,
                                (string)v[5]!, (string)v[6]!, (string)v[7]!, mail == "" ? null : mail);
        Info($"Cliente registrado con clave {id}.");
    }

    void AltaVehiculo()
    {
        var sucursales = Db.Tabla("SELECT numsuc, descrip FROM sucursales ORDER BY numsuc").Rows.Cast<DataRow>()
            .Select(r => new Item(Convert.ToInt32(r[0]), $"{r[0]} - {r[1]}")).ToArray();
        var categorias = Db.Tabla("SELECT idcat, nombre_cat, tarifa_dia FROM categorias_vehiculo ORDER BY idcat").Rows.Cast<DataRow>()
            .Select(r => new Item(Convert.ToInt32(r[0]),
                $"{r[1]} (${Convert.ToDecimal(r[2]).ToString("#,##0.00", CultureInfo.InvariantCulture)}/día)")).ToArray();

        var v = Capturar("Registrar vehículo", new[]
        {
            new Campo { Etiqueta = "Número económico", Max = 12, Mayusculas = true, Defecto = "ECO-" },
            new Campo { Etiqueta = "Sucursal", Tipo = Tipo.Lista, Items = sucursales },
            new Campo { Etiqueta = "Categoría", Tipo = Tipo.Lista, Items = categorias },
            new Campo { Etiqueta = "Marca", Max = 20, Mayusculas = true },
            new Campo { Etiqueta = "Modelo", Max = 20, Mayusculas = true },
            new Campo { Etiqueta = "Año", Tipo = Tipo.Entero, Max = 4, Defecto = DateTime.Today.Year.ToString() },
            new Campo { Etiqueta = "Placas", Max = 12, Mayusculas = true },
        });

        Db.AltaVehiculo((string)v[0]!, (int)v[1]!, (int)v[2]!, (string)v[3]!, (string)v[4]!, (int)v[5]!, (string)v[6]!);
        Info($"Vehículo {v[0]} registrado (queda DISPONIBLE por trigger).");
    }

    void AltaMantenimiento()
    {
        var vehiculos = Db.Tabla("SELECT v.numeco, v.marca, v.modelo FROM vehiculos v ORDER BY v.numeco").Rows.Cast<DataRow>()
            .Select(r => new Item(Convert.ToString(r[0])!, $"{r[0]} - {r[1]} {r[2]}")).ToArray();
        if (vehiculos.Length == 0) throw new Exception("No hay vehículos registrados.");

        var v = Capturar("Registrar mantenimiento", new[]
        {
            new Campo { Etiqueta = "Vehículo", Tipo = Tipo.Lista, Items = vehiculos },
            new Campo { Etiqueta = "Descripción", Max = 80 },
            new Campo { Etiqueta = "Costo estimado", Tipo = Tipo.Decimal, Requerido = false, Defecto = "0" },
        });

        string eco = (string)v[0]!;
        int id = Db.AltaMantenimiento(eco, (string)v[1]!, (decimal)v[2]!);
        Info($"Mantenimiento #{id} registrado. El vehículo {eco} queda en MANTENIMIENTO.");
    }

    // ---------------- BAJAS ----------------
    void BajaCliente()
    {
        var s = Sec("Clientes");
        int clave = Convert.ToInt32(Seleccionado(s, "clave"));
        string nom = Convert.ToString(Seleccionado(s, "nomcompleto")) ?? "";
        if (!Confirmar($"¿Eliminar al cliente {clave} - {nom}?")) return;

        int filas = Db.BajaCliente(clave);
        Info(filas == 0 ? "No existe un cliente con esa clave." : "Cliente eliminado.");
    }

    void BajaVehiculo()
    {
        var s = Sec("Vehículos");
        string eco = Convert.ToString(Seleccionado(s, "numeco")) ?? "";
        if (!Confirmar($"¿Eliminar el vehículo {eco}?")) return;

        int filas = Db.BajaVehiculo(eco);
        Info(filas == 0 ? "No existe un vehículo con ese número económico." : "Vehículo eliminado.");
    }

    void BajaMantenimiento()
    {
        var s = Sec("Mantenimientos");
        int id = Convert.ToInt32(Seleccionado(s, "idmanto"));
        if (!Confirmar($"¿Eliminar el mantenimiento {id}?")) return;

        Db.BajaMantenimiento(id);
        Info("Mantenimiento eliminado.");
    }
}
