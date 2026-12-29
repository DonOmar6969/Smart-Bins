using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

namespace SmartBins
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            try { using var conexion = SmartBins.Datos.AlmacenamientoLocal.Abrir(); }
            catch (Exception ex) { MessageBox.Show($"No se pudo abrir la base de datos: {ex.Message}"); Shutdown(); return; }
            base.OnStartup(e);

            // Un único manejador cubre las imágenes actuales y las que se agreguen después.
            EventManager.RegisterClassHandler(
                typeof(Image),
                UIElement.MouseLeftButtonUpEvent,
                new MouseButtonEventHandler(AbrirImagenAmpliada));

            // Barra de título oscura para todas las ventanas (principal, configuración,
            // estaciones y diálogos) sin tener que tocar cada una.
            EventManager.RegisterClassHandler(
                typeof(Window),
                FrameworkElement.LoadedEvent,
                new RoutedEventHandler(AplicarBarraTituloOscura));
        }

        private static void AbrirImagenAmpliada(object sender, MouseButtonEventArgs e)
        {
            if (sender is not Image { Source: not null } imagen ||
                imagen.ActualWidth <= 0 ||
                imagen.ActualHeight <= 0 ||
                Window.GetWindow(imagen) is VisorImagenVentana)
            {
                return;
            }

            var propietario = Window.GetWindow(imagen);
            var visor = new VisorImagenVentana(imagen.Source)
            {
                Owner = propietario
            };

            visor.ShowDialog();
        }

        private static void AplicarBarraTituloOscura(object sender, RoutedEventArgs e)
        {
            if (sender is not Window ventana)
                return;

            IntPtr hwnd = new WindowInteropHelper(ventana).Handle;
            if (hwnd == IntPtr.Zero)
                return;

            int activar = 1;
            // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE (Windows 10 20H1+ y Windows 11).
            // Builds anteriores de Windows 10 usaban el valor 19. Si ninguno existe, no pasa nada.
            if (DwmSetWindowAttribute(hwnd, 20, ref activar, sizeof(int)) != 0)
                DwmSetWindowAttribute(hwnd, 19, ref activar, sizeof(int));
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int atributo, ref int valor, int tamano);
    }
}
