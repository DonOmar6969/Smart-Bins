using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace SmartBins.Servicios.Pantallas
{
    /// <summary>
    /// Área de pantalla asignada a una ventana, en píxeles de dispositivo.
    /// </summary>
    public readonly record struct AreaPantalla(int Izquierda, int Arriba, int Ancho, int Alto, bool Maximizar);

    /// <summary>
    /// Detecta los monitores conectados y reparte las ventanas de las estaciones entre ellos.
    /// </summary>
    /// <remarks>
    /// Reglas:
    /// • Los monitores se ordenan de izquierda a derecha (y de arriba a abajo), así la
    ///   Estación 1 queda en el monitor más a la izquierda, igual que en la línea física.
    /// • Si hay tantos monitores como estaciones (o más), cada estación ocupa un monitor completo.
    /// • Si hay más estaciones que monitores, las estaciones consecutivas comparten monitor
    ///   y se acomodan en mosaico (por ejemplo, 3 estaciones en 2 monitores → 2 + 1).
    /// </remarks>
    public static class DistribucionMonitoresService
    {
        public sealed record MonitorDetectado(int Izquierda, int Arriba, int Ancho, int Alto, bool EsPrincipal);

        /// <summary>Monitores conectados con su área de trabajo (sin barra de tareas), ordenados.</summary>
        public static IReadOnlyList<MonitorDetectado> ObtenerMonitores()
        {
            var monitores = new List<MonitorDetectado>();

            MonitorEnumProc callback = (IntPtr hMonitor, IntPtr hdcMonitor, ref RECT rectMonitor, IntPtr datos) =>
            {
                var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                if (GetMonitorInfo(hMonitor, ref info))
                {
                    RECT area = info.rcWork;
                    monitores.Add(new MonitorDetectado(
                        area.Left, area.Top,
                        area.Right - area.Left, area.Bottom - area.Top,
                        (info.dwFlags & MONITORINFOF_PRIMARY) != 0));
                }
                return true;
            };

            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero);
            GC.KeepAlive(callback);

            return monitores
                .OrderBy(m => m.Izquierda)
                .ThenBy(m => m.Arriba)
                .ToList();
        }

        /// <summary>
        /// Calcula el área de cada ventana, en el mismo orden de las estaciones.
        /// Devuelve una lista vacía si no se pudo detectar ningún monitor.
        /// </summary>
        public static IReadOnlyList<AreaPantalla> CalcularAreas(int cantidadVentanas, bool excluirMonitorPrincipal = false)
        {
            if (cantidadVentanas <= 0)
                return Array.Empty<AreaPantalla>();

            List<MonitorDetectado> monitores = ObtenerMonitores().ToList();

            // Opcional: dejar libre el monitor del supervisor cuando hay más de uno.
            if (excluirMonitorPrincipal && monitores.Count > 1)
                monitores = monitores.Where(m => !m.EsPrincipal).ToList();

            if (monitores.Count == 0)
                return Array.Empty<AreaPantalla>();

            var areas = new List<AreaPantalla>(cantidadVentanas);
            int porMonitor = cantidadVentanas / monitores.Count;
            int sobrantes = cantidadVentanas % monitores.Count;

            for (int i = 0; i < monitores.Count; i++)
            {
                int ventanasEnMonitor = porMonitor + (i < sobrantes ? 1 : 0);
                if (ventanasEnMonitor > 0)
                    areas.AddRange(DividirMonitor(monitores[i], ventanasEnMonitor));
            }

            return areas;
        }

        /// <summary>
        /// Prepara la ventana para abrirse en el área indicada. Llamar antes de Show().
        /// </summary>
        public static void Colocar(Window ventana, AreaPantalla area)
        {
            ventana.WindowStartupLocation = WindowStartupLocation.Manual;
            ventana.WindowState = WindowState.Normal;

            ventana.SourceInitialized += (_, _) =>
            {
                // Convierte píxeles de dispositivo a unidades de WPF con la escala real de la ventana.
                Matrix aWpf = PresentationSource.FromVisual(ventana)?.CompositionTarget?.TransformFromDevice
                              ?? Matrix.Identity;
                Point superiorIzquierda = aWpf.Transform(new Point(area.Izquierda, area.Arriba));
                Point inferiorDerecha = aWpf.Transform(new Point(area.Izquierda + area.Ancho, area.Arriba + area.Alto));

                ventana.Left = superiorIzquierda.X;
                ventana.Top = superiorIzquierda.Y;
                ventana.Width = inferiorDerecha.X - superiorIzquierda.X;
                ventana.Height = inferiorDerecha.Y - superiorIzquierda.Y;
            };

            // Ya ubicada en su monitor, la maximiza ahí mismo (cuando tiene el monitor para ella sola).
            if (area.Maximizar)
                ventana.Loaded += (_, _) => ventana.WindowState = WindowState.Maximized;
        }

        private static IEnumerable<AreaPantalla> DividirMonitor(MonitorDetectado monitor, int cantidad)
        {
            if (cantidad == 1)
            {
                yield return new AreaPantalla(monitor.Izquierda, monitor.Arriba, monitor.Ancho, monitor.Alto, true);
                yield break;
            }

            // Mosaico: 2 → lado a lado, 3-4 → 2x2, 5-6 → 3x2, etc.
            int columnas = (int)Math.Ceiling(Math.Sqrt(cantidad));
            int filas = (int)Math.Ceiling((double)cantidad / columnas);
            int ancho = monitor.Ancho / columnas;
            int alto = monitor.Alto / filas;

            for (int i = 0; i < cantidad; i++)
            {
                int columna = i % columnas;
                int fila = i / columnas;
                yield return new AreaPantalla(
                    monitor.Izquierda + columna * ancho,
                    monitor.Arriba + fila * alto,
                    ancho, alto, false);
            }
        }

        // ------------------------------------------------------------------
        // Win32
        // ------------------------------------------------------------------

        private const uint MONITORINFOF_PRIMARY = 1;

        private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        [DllImport("user32.dll")]
        private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

        [DllImport("user32.dll")]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);
    }
}
