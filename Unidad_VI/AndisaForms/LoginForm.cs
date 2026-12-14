namespace AndisaForms;

public class LoginForm : Form
{
    readonly TextBox txtServidor = new() { Text = @"(localdb)\MSSQLLocalDB", Dock = DockStyle.Fill };
    readonly ComboBox cboMedio = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    readonly CheckBox chkWindows = new() { Text = "Autenticación de Windows", Checked = false, AutoSize = true };
    readonly TextBox txtUsuario = new() { Dock = DockStyle.Fill };
    readonly TextBox txtPassword = new() { Dock = DockStyle.Fill, UseSystemPasswordChar = true };
    readonly Button btnConectar = new() { Text = "Iniciar sesión", Height = 34, Dock = DockStyle.Fill };
    readonly Button btnSalir = new() { Text = "Salir", Height = 34, Dock = DockStyle.Fill };
    readonly Label lblEstado = new() { AutoSize = true, ForeColor = Color.DimGray, MaximumSize = new Size(380, 0), Text = "Usa el usuario y la contraseña de 5_ANDISA_roles_usuarios.sql." };

    public LoginForm()
    {
        Text = "ANDISA - Inicio de sesión";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(440, 450);
        Font = new Font("Segoe UI", 10f);

        var titulo = new Label
        {
            Text = "ANDISA",
            Font = new Font("Segoe UI", 22f, FontStyle.Bold),
            ForeColor = Color.FromArgb(0, 102, 153),
            Dock = DockStyle.Top,
            Height = 52,
            TextAlign = ContentAlignment.BottomCenter
        };
        var sub = new Label
        {
            Text = "Renta de vehículos · Conexión a la base de datos",
            Dock = DockStyle.Top,
            Height = 28,
            TextAlign = ContentAlignment.TopCenter,
            ForeColor = Color.DimGray
        };

        cboMedio.Items.AddRange(new object[] { "Clases nativas de .NET (SqlClient)", "OleDb", "ODBC" });
        cboMedio.SelectedIndex = 0;

        var t = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Padding = new Padding(24, 8, 24, 0),
            ColumnCount = 2,
            RowCount = 6,
            Height = 240
        };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68));
        for (int i = 0; i < 6; i++) t.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));

        t.Controls.Add(Etiqueta("Servidor"), 0, 0); t.Controls.Add(txtServidor, 1, 0);
        t.Controls.Add(Etiqueta("Conectar por"), 0, 1); t.Controls.Add(cboMedio, 1, 1);
        t.Controls.Add(chkWindows, 1, 2);
        t.Controls.Add(Etiqueta("Usuario"), 0, 3); t.Controls.Add(txtUsuario, 1, 3);
        t.Controls.Add(Etiqueta("Contraseña"), 0, 4); t.Controls.Add(txtPassword, 1, 4);

        var botones = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 50,
            Padding = new Padding(24, 6, 24, 0),
            ColumnCount = 2
        };
        botones.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
        botones.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
        botones.Controls.Add(btnConectar, 0, 0);
        botones.Controls.Add(btnSalir, 1, 0);

        var pnlEstado = new Panel { Dock = DockStyle.Fill, Padding = new Padding(24, 8, 24, 8) };
        pnlEstado.Controls.Add(lblEstado);

        Controls.Add(pnlEstado);
        Controls.Add(botones);
        Controls.Add(t);
        Controls.Add(sub);
        Controls.Add(titulo);

        chkWindows.CheckedChanged += (_, _) =>
        {
            txtUsuario.Enabled = txtPassword.Enabled = !chkWindows.Checked;
            if (!chkWindows.Checked) txtUsuario.Focus();
        };
        btnConectar.Click += (_, _) => Conectar();
        btnSalir.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        AcceptButton = btnConectar;
        CancelButton = btnSalir;
    }

    static Label Etiqueta(string s) => new()
    {
        Text = s,
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleLeft
    };

    void Conectar()
    {
        lblEstado.Text = "";
        if (!chkWindows.Checked && txtUsuario.Text.Trim() == "")
        {
            lblEstado.Text = "Escribe el usuario.";
            return;
        }

        var medio = (Medio)(cboMedio.SelectedIndex + 1);
        UseWaitCursor = true;
        btnConectar.Enabled = false;
        lblEstado.ForeColor = Color.DimGray;
        lblEstado.Text = "Conectando por " + medio + "...";
        Application.DoEvents();

        bool ok = Db.Conectar(medio, txtServidor.Text.Trim(), chkWindows.Checked,
                              txtUsuario.Text.Trim(), txtPassword.Text, out string errores);

        UseWaitCursor = false;
        btnConectar.Enabled = true;

        if (ok)
        {
            DialogResult = DialogResult.OK;
            Close();
        }
        else
        {
            lblEstado.ForeColor = Color.Firebrick;
            lblEstado.Text = "No se pudo establecer la conexión por " + medio + ":\n" + errores;
        }
    }
}
