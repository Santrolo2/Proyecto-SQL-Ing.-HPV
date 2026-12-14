namespace AndisaForms;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

        // Login -> menú principal; al cerrar sesión se vuelve al login.
        while (true)
        {
            using (var login = new LoginForm())
            {
                if (login.ShowDialog() != DialogResult.OK) return;
            }

            bool cerrarSesion;
            using (var main = new MainForm())
            {
                Application.Run(main);
                cerrarSesion = main.CerrarSesion;
            }
            Db.Desconectar();
            if (!cerrarSesion) return;
        }
    }
}
