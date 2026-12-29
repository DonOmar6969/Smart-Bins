using System.Windows;
using System.Windows.Controls;

namespace SmartBins
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            Navegar(new Vistas.InicioVistaPagina(), "Inicio");
        }

        private void Inicio_Click(object sender, RoutedEventArgs e) =>
            Navegar(new Vistas.InicioVistaPagina(), "Inicio");

        private void Produccion_Click(object sender, RoutedEventArgs e)
        {
            Navegar(new Vistas.ProduccionSupervisorVistaPagina(), "Produccion");
        }

        private void Configuracion_Click(object sender, RoutedEventArgs e)
        {
            var ventana = new Vistas.ConfiguracionVistaPagina { Owner = this };
            ventana.ShowDialog();
        }

        private void Navegar(Page pagina, string seccion)
        {
            AreaContenido.Navigate(pagina);

            IEnumerable<Button> botonesPie = PieMenuExpandido.Child is Panel panelPie
                ? panelPie.Children.OfType<Button>()
                : Enumerable.Empty<Button>();

            foreach (Button boton in MenuExpandido.Children.OfType<Button>().Concat(botonesPie))
            {
                bool activo = string.Equals(boton.Tag?.ToString(), seccion, StringComparison.Ordinal);
                if (activo)
                {
                    // Los colores salen del tema (App.xaml), no de valores fijos.
                    boton.SetResourceReference(BackgroundProperty, "MenuActivoBackgroundBrush");
                    boton.SetResourceReference(ForegroundProperty, "MenuActivoForegroundBrush");
                    boton.FontWeight = FontWeights.SemiBold;
                }
                else
                {
                    // ClearValue devuelve el control a su estilo, así el hover sigue funcionando.
                    boton.ClearValue(BackgroundProperty);
                    boton.ClearValue(ForegroundProperty);
                    boton.ClearValue(FontWeightProperty);
                }
            }
        }

        private void AcercaDe_Click(object sender, RoutedEventArgs e)
        {
            Servicios.DialogoSmart.Mostrar(
                "Smart Bins\nVersión 1.0\n\nSistema para la gestión de inventario, ensambles y producción.\nDesarrollado para EATON.",
                "Acerca de Smart Bins",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        private void AreaContenido_Navigated(object sender, System.Windows.Navigation.NavigationEventArgs e)
        {
        }
    }
}
