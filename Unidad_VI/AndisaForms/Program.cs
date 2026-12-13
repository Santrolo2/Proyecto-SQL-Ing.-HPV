using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Data.SqlClient;
using System.Text.Json;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new Ventana());
    }
}

sealed class Ventana : Form
{
    readonly WebView2 browser = new() { Dock = DockStyle.Fill };
    readonly Datos db = new();
    const string Home = "https://andisa.local/index.html";
    bool busy;

    public Ventana()
    {
        Text = "Sistema ANDISA — Inicio de sesión | SQL Server";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new(486, 604);
        MinimumSize = Size;
        Controls.Add(browser);
        FormClosed += (_, _) => db.Dispose();
        Shown += async (_, _) =>
        {
            try
            {
                var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AndisaForms");
                await browser.EnsureCoreWebView2Async(await CoreWebView2Environment.CreateAsync(null, folder));
                var web = browser.CoreWebView2;
                web.SetVirtualHostNameToFolderMapping("andisa.local", Path.Combine(AppContext.BaseDirectory, "web"), CoreWebView2HostResourceAccessKind.Deny);
                web.Settings.AreDefaultContextMenusEnabled = web.Settings.AreBrowserAcceleratorKeysEnabled = false;
                web.Settings.AreDevToolsEnabled = false;
                web.Settings.IsPasswordAutosaveEnabled = false;
                web.Settings.IsGeneralAutofillEnabled = false;
                web.NavigationStarting += (_, e) => e.Cancel = e.Uri != Home;
                web.NewWindowRequested += (_, e) => e.Handled = true;
                web.WebMessageReceived += Receive;
                browser.Source = new Uri(Home);
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Inicio de WebView2"); Close(); }
        };
    }

    void ResizeFor(bool logged)
    {
        WindowState = FormWindowState.Normal;
        MinimumSize = Size.Empty;
        ClientSize = logged ? new(1100, 680) : new(486, 604);
        MinimumSize = logged ? new(870, 590) : Size;
        var bounds = Screen.FromControl(this).WorkingArea;
        Size = new(Math.Min(Width, bounds.Width), Math.Min(Height, bounds.Height));
        CenterToScreen();
        Text = logged ? "Sistema ANDISA — Renta de vehículos | SQL Server" : "Sistema ANDISA — Inicio de sesión | SQL Server";
    }

    async void Receive(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (busy || e.Source != Home) return;
        busy = true;
        object response;
        try
        {
            var p = JsonSerializer.Deserialize<Dictionary<string,string>>(e.WebMessageAsJson)!;
            var action = p["action"];
            object? data = null;
            if (action == "export")
            {
                db.Autorizar(action);
                using var dialog = new SaveFileDialog { Filter = "CSV para Excel|*.csv", FileName = "Movimientos-ANDISA.csv" };
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    File.WriteAllText(dialog.FileName, p["csv"], System.Text.Encoding.UTF8);
                    data = "Archivo guardado.";
                }
            }
            else data = await Task.Run(() => db.Run(action, p));
            if (action is "login" or "logout") ResizeFor(action == "login");
            response = new { data };
        }
        catch (SqlException ex)
        {
            response = new { error = ex.Number switch {
                18456 => "SQL Server rechazó el usuario o la contraseña. Verifica la cuenta y la autenticación seleccionadas.",
                229 or 230 => "Tu cuenta no tiene permiso para esta acción.",
                2627 or 2601 => "Ya existe un cliente con esa licencia.",
                547 => "Revisa las relaciones y el saldo. No se puede eliminar un cliente con contratos ni pagar de más.",
                _ => ex.Message
            }, original = ex.Message };
        }
        catch (Exception ex) { response = new { error = ex.Message }; }
        finally { busy = false; }
        if (!IsDisposed) browser.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(response));
    }
}
