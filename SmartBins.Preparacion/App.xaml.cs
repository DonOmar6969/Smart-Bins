using System.Windows;

namespace SmartBins.Preparacion;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        try { using var conexion = SmartBins.Datos.AlmacenamientoLocal.Abrir(); }
        catch (Exception ex) { MessageBox.Show($"No se pudo abrir la base de datos: {ex.Message}"); Shutdown(); return; }
        base.OnStartup(e);
    }
}
