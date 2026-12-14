using System.Globalization;

namespace AndisaForms;

public enum Tipo { Texto, Entero, Decimal, Fecha, Lista }

public class Item
{
    public object Valor { get; }
    public string Texto { get; }
    public Item(object valor, string texto) { Valor = valor; Texto = texto; }
    public override string ToString() => Texto;
}

public class Campo
{
    public string Etiqueta = "";
    public Tipo Tipo = Tipo.Texto;
    public int Max = 50;
    public bool Requerido = true;
    public bool Mayusculas = false;
    public Item[]? Items;
    public string Defecto = "";
    internal Control? Ctl;
}

/// <summary>Diálogo genérico de captura: construye los controles según la lista de campos.</summary>
public class CapturaForm : Form
{
    readonly Campo[] campos;
    public object?[] Valores { get; private set; } = Array.Empty<object?>();

    public CapturaForm(string titulo, Campo[] campos)
    {
        this.campos = campos;
        Text = titulo;
        Font = new Font("Segoe UI", 10f);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;

        var t = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            Padding = new Padding(16, 16, 16, 4)
        };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 280));

        foreach (var c in campos)
        {
            var lbl = new Label
            {
                Text = c.Etiqueta + (c.Requerido ? " *" : ""),
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(3, 9, 12, 3)
            };
            Control ctl;
            switch (c.Tipo)
            {
                case Tipo.Fecha:
                    ctl = new DateTimePicker
                    {
                        Format = DateTimePickerFormat.Custom,
                        CustomFormat = "yyyy-MM-dd",
                        Value = DateTime.Today.AddYears(-25),
                        MaxDate = DateTime.Today
                    };
                    break;
                case Tipo.Lista:
                    var cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
                    if (c.Items != null) cb.Items.AddRange(c.Items);
                    if (cb.Items.Count > 0) cb.SelectedIndex = 0;
                    ctl = cb;
                    break;
                default:
                    var tb = new TextBox { MaxLength = c.Max, Text = c.Defecto };
                    if (c.Mayusculas) tb.CharacterCasing = CharacterCasing.Upper;
                    ctl = tb;
                    break;
            }
            ctl.Dock = DockStyle.Fill;
            c.Ctl = ctl;
            t.Controls.Add(lbl);
            t.Controls.Add(ctl);
        }

        var btnOk = new Button { Text = "Guardar", Width = 100, Height = 32, DialogResult = DialogResult.None };
        var btnCancel = new Button { Text = "Cancelar", Width = 100, Height = 32, DialogResult = DialogResult.Cancel };
        var pie = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            FlowDirection = FlowDirection.RightToLeft,
            Height = 52,
            Padding = new Padding(12, 8, 12, 8)
        };
        pie.Controls.Add(btnCancel);
        pie.Controls.Add(btnOk);

        Controls.Add(pie);
        Controls.Add(t);
        ClientSize = new Size(550, campos.Length * 40 + 20 + 56);
        AcceptButton = btnOk;
        CancelButton = btnCancel;

        btnOk.Click += (_, _) => Aceptar();
    }

    void Aceptar()
    {
        var res = new object?[campos.Length];
        for (int i = 0; i < campos.Length; i++)
        {
            var c = campos[i];
            string s = "";
            if (c.Ctl is TextBox tb) s = tb.Text.Trim();

            switch (c.Tipo)
            {
                case Tipo.Texto:
                    if (s == "" && c.Requerido) { Error(c, "es obligatorio."); return; }
                    res[i] = c.Mayusculas ? s.ToUpper() : s;
                    break;
                case Tipo.Entero:
                    if (!int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n))
                        { Error(c, "debe ser un número entero."); return; }
                    res[i] = n;
                    break;
                case Tipo.Decimal:
                    if (s == "") { res[i] = 0m; break; }
                    if (!decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal d) || d < 0)
                        { Error(c, "debe ser un número positivo (usa punto decimal)."); return; }
                    res[i] = d;
                    break;
                case Tipo.Fecha:
                    res[i] = ((DateTimePicker)c.Ctl!).Value.Date;
                    break;
                case Tipo.Lista:
                    var it = ((ComboBox)c.Ctl!).SelectedItem as Item;
                    if (it == null) { Error(c, "es obligatorio."); return; }
                    res[i] = it.Valor;
                    break;
            }
        }
        Valores = res;
        DialogResult = DialogResult.OK;
        Close();
    }

    void Error(Campo c, string msg) => MessageBox.Show(this, $"\"{c.Etiqueta}\" {msg}", "Dato no válido",
                                                       MessageBoxButtons.OK, MessageBoxIcon.Warning);
}
