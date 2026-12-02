#pragma warning disable CA1416
#pragma warning disable IDE0090
#pragma warning disable IDE0044
#pragma warning disable IDE0028

using iio;
using Microsoft.Win32;
using NumSharp;
using NumSharp.Utilities;
using ScottPlot;
using ScottPlot.Plottables;
using ScottPlot.Statistics;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using static OpenTK.Graphics.OpenGL.GL;

namespace Captura_Eventos_AD7606
{
    /// <summary>
    /// Interaction logic for VentanaGrafico.xaml
    /// </summary>
    public partial class VentanaPseudoOsciloscopio : UserControl
    {
        // ############ CONSTANTES ############
        const int TAMANOBUFFER = 8192;                                 // Tamaño del buffer (número de medidas leidas cada vez) para calibrar
        bool NO_TEST = true;                           // Para hacer test de ondas y pruebas
        const int TIMEOUT_LECTURA = 2000;                                       // Tiempo de espera para lectura del dispositivo. Si se supera se lanza excepcion
        public static readonly ScottPlot.Color[] ColoresGraficas =              // Colores para las gráficas
            {
                ScottPlot.Color.FromHex("#1F77B4"),
                ScottPlot.Color.FromHex("#FF7F0E"),
                ScottPlot.Color.FromHex("#2CA02C"),
                ScottPlot.Color.FromHex("#D62728"),
                ScottPlot.Color.FromHex("#9467BD"),
                ScottPlot.Color.FromHex("#8C564B"),
                ScottPlot.Color.FromHex("#E377C2"),
                ScottPlot.Color.FromHex("#7F7F7F"),
            };



        // ############ VARIABLES GLOBALES ############
        //private readonly MainWindow _mainWindow;
        private List<List<double>> Cola_Medidas = new List<List<double>>();                     // Cola que alamacena las medidas Pre y Post eventos
                                                                                                // La lista tiene listas para todos los canales, aunque algun canal esté vacio
                                                                                                // Datos de los muestreos de los canales (nanosegundos , CH1 (en milivoltios), CH2....)
        private string RutaArchivosConfiguracion = "";
        private string archivo_configuracion = "";                      // Guardo el archivo que se estableció en la configuración por si acaso se vuelve a configurar
        private bool ContinuarCapturando = false;
        Context ctx;                                                    // Contexto de lectura
        Device ad7606;                                                  // Dispositivo Ad7606
        IOBuffer buffer;                                                // Para facilitar la limpieza de la cola, necesito  capturar aproximadamente un segundo.
                                                                        // Al principio se hace una calibración para calcular cuantas muestras son un segundo, dependiendo de oversamplig y otros factores
        bool ad7606_calibrado = false;
        bool autoescalar_grafica_y = false;
        private CancellationTokenSource _cts;
        private Task procesocapturador;


        // ############ CONFIGURACION DE LAS MEDIDAS DE OSCILOSCOPIO ##########
        private uint Tamanobuffer = 20000;                                // Tamaño del buffer (número de medidas leidas cada vez).    # (22000 = aproximadamente 1 segundo)
        private List<double[]> Medidas = new List<double[]>();                  // Datos a representar
        private List<int> IndiceMedidasGraficas = new List<int>();                // Almacena el indice dentro de Medidas donde se alojan los datos


        // ############ CONFIGURACIONES QUE SE LEEN DEL ARCHIVO CONFIG.INI ############
        public ConfiguracionMedidas configuracion;


        // ############ EVENTOS ############
        public event Action<string, string> Escribir_Log;                       // Para mandar mensajes al log, que gestiona MainWindow



        public VentanaPseudoOsciloscopio()
        {
            InitializeComponent();
            RutaArchivosConfiguracion = Directory.GetCurrentDirectory() + System.IO.Path.DirectorySeparatorChar + "conf";
        }


        



        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            BtnIniciar.Visibility = Visibility.Hidden;
            Establecer_Estado_Controles();
        }


        private void Establecer_Estado_Controles()
        {
            // Establece el estado inicial de los defectos. visibles o no.
            TextBlock_Ver.Visibility = Visibility.Hidden;
            Borde_Ver.Visibility = Visibility.Hidden;

            checkBoxCH1.Visibility = Visibility.Hidden;
            checkBoxCH2.Visibility = Visibility.Hidden;
            checkBoxCH3.Visibility = Visibility.Hidden;
            checkBoxCH4.Visibility = Visibility.Hidden;
            checkBoxCH5.Visibility = Visibility.Hidden;
            checkBoxCH6.Visibility = Visibility.Hidden;
            checkBoxCH7.Visibility = Visibility.Hidden;
            checkBoxCH8.Visibility = Visibility.Hidden;

            checkBoxEjes.Visibility = Visibility.Hidden;
            checkBoxPuntos.Visibility = Visibility.Hidden;
            checkBoxCoincideCero.Visibility = Visibility.Hidden;
            checkBoxAutoescalaY.Visibility = Visibility.Hidden;

            Grafico.Visibility = Visibility.Hidden;

            BtnIniciar_Texto.Text = "Calibrar";
            BtnIniciar_Imagen.Source = new BitmapImage(new Uri("pack://application:,,,/Imagenes/grabar_continua.png"));
        }



        private async void Window_Unloaded(object sender, RoutedEventArgs e)
        {
            // Tareas al cerrar el control. Lo implemetne para cerrar el posible proceso en segundo plano.
            // Paro proceso en segundo plano de captura por si estuviera en marcha
            ContinuarCapturando = false;
            await DetenerYEsperarAsync_HiloCapturador();

            // Libero los recursos IIO
            try { buffer?.Dispose(); } catch { }
            try { ad7606 = null; } catch { }
            try { ctx?.Dispose(); } catch { }
            try { _cts?.Dispose(); } catch { }

            buffer = null;
            ctx = null;
        }


        private async void BtnAbrirConfiguracion_Click(object sender, RoutedEventArgs e)
        {
            Escribir_Log?.Invoke("Debug", "Se entra en la ventana de configuracion desde la ventana de PseudoOsciloscopio"); 
            bool se_estaba_capturando = ContinuarCapturando;
            ContinuarCapturando = false;            // Si se estaba capturando lo paro 

            WindowConfiguracion wdwConfiguracion = new WindowConfiguracion(configuracion, archivo_configuracion);
            bool? resultado = wdwConfiguracion.ShowDialog();
            if (resultado == true)
            {
                // Se acepto una nueva configuracion
                configuracion = wdwConfiguracion.configuracion;                         // Traigo la configuracion
                archivo_configuracion = wdwConfiguracion.archivo_configuracion;         // Traigo el archivo donde se grabó (si se hizo) para tenerlo en cuenta si se vuelve a configurar
                BtnIniciar.Visibility = Visibility.Visible;
                ad7606_calibrado = false;

                // Paro proceso en segundo plano de captura por si estuviera en marcha
                ContinuarCapturando = false;
                await DetenerYEsperarAsync_HiloCapturador();

                // Limpiar los plots
                Grafico.Plot.Clear();
                Grafico.Refresh();
                if (Medidas.Count > 0) Medidas.Clear();
                //Actualizar_estado_checkbox();       // Asi esconde todos de nuevo

                Establecer_Estado_Controles();
            }
            else
            {
                // Se canceló una nueva configuracion
                if (se_estaba_capturando) ContinuarCapturando = true;   // Si se estaba capturando lo vuelvo a retomar.
            }
        }
            





        private async void BtnSalir_Click(object sender, RoutedEventArgs e)
        {
            // Paro proceso en segundo plano de captura por si estuviera en marcha
            // Este paso no es necesario porque4 ya se liberan recuros al derrar el control 
            ContinuarCapturando = false;
            await DetenerYEsperarAsync_HiloCapturador();

            // Libero los recursos IIO
            try { buffer?.Dispose(); } catch { }
            try { ad7606 = null; } catch { }
            try { ctx?.Dispose(); } catch { }
            try { _cts?.Dispose(); } catch { }

            buffer = null;
            ctx = null;


            // Dejo el UserControl vacío
            if (Window.GetWindow(this) is MainWindow ventana)
            {
                // Accede a un control público o propiedad de MainWindow
                ventana.AreaPrincipal.Content = null;
                ventana.Resetear_botones();
            }
        }



        private async void BtnIniciar_Click(object sender, RoutedEventArgs e)
        {
            // Ya se ha configurado y se inicia el proceso de captura
            bool todo_ok = false;

            if (!ad7606_calibrado)
            {
                //todo_ok = Iniciar_ad7606();


                await Task.Run(() =>
                {
                    // Trabajo pesado aquí
                    todo_ok = Iniciar_ad7606();                 // Lo ejecuto en asincrono para que no cargue el proceso y se pueda actualizar la ventana 
                });


                if (todo_ok)
                    //todo_ok = Calibrar_ad7606();

                    await Task.Run(() =>
                    {
                        // Trabajo pesado aquí
                        todo_ok = Calibrar_ad7606();            // Lo ejecuto en asincrono para que no cargue el proceso y se pueda actualizar la ventana 
                    });




                if (todo_ok)
                {
                    ad7606_calibrado = true;
                    // Actualizo aspecto de boton de capturar
                    BtnIniciar_Texto.Text = "Capturar";
                    BtnIniciar_Imagen.Source = new BitmapImage(new Uri("pack://application:,,,/Imagenes/play.png"));
                    // Restauro el buffer para no tener en cuenta los datos de la calibración
                   buffer?.Dispose();
                    buffer = new IOBuffer(ad7606, Tamanobuffer);
                }
                else
                {
                    //MessageBox.Show("Error en la inicialización o calibración del dispositivo AD7606", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    BtnIniciar_Texto.Text = "Calibrar";
                    BtnIniciar_Imagen.Source = new BitmapImage(new Uri("pack://application:,,,/Imagenes/grabar_continua.png"));

                    if (Window.GetWindow(this) is MainWindow ventana)
                    {
                        ventana.es_posible_salir_tarea = true;
                    }
                }




            }
            else
            {
                // Se ha pulsado por segunda vez despues de configurar y calibrar
                if (!ContinuarCapturando)
                {
                    // Se ha pulsado para iniciar a capturar
                    ContinuarCapturando = true;

                    // Actualizo aspecto de boton de capturar
                    BtnIniciar_Texto.Text = "Parar";
                    BtnIniciar_Imagen.Source = new BitmapImage(new Uri("pack://application:,,,/Imagenes/pausa.png"));
                    Grafico.Visibility = Visibility.Visible;
                    // Impido en la ventana cambiar de tarea
                    if (Window.GetWindow(this) is MainWindow ventana)
                    {
                        ventana.es_posible_salir_tarea = false;
                    }

                    // Para no bloquear el programa por la demanda de la captura continua, se ejecutará la captura en segundo plano. 
                    if (procesocapturador != null && !procesocapturador.IsCompleted)
                        return;
                    _cts = new CancellationTokenSource();
                    procesocapturador = Task.Run(() => Procesocapturador_DoWork(_cts.Token));
                    await procesocapturador;
                    //Leer_datos_ad7606();
                }
                else
                {
                    // Se estaba capturando => PARAR
                    // Paro proceso en segundo plano de captura
                    ContinuarCapturando = false;
                    await DetenerYEsperarAsync_HiloCapturador();
                    Escribir_Log?.Invoke("Debug", "Se para el proceso de captura en segundo plano (PseudoOsciloscopio)");
                    // Permito en la ventana cambiar de tarea
                    if (Window.GetWindow(this) is MainWindow ventana)
                    {
                        ventana.es_posible_salir_tarea = true;
                    }

                    // Actualizo aspecto de boton de capturar
                    BtnIniciar_Texto.Text = "Capturar";
                    BtnIniciar_Imagen.Source = new BitmapImage(new Uri("pack://application:,,,/Imagenes/play.png"));
                }
            }
        }



        public bool Iniciar_ad7606()
        {
            string valores_str;

            Escribir_Log?.Invoke("Debug", "Se empieza a inicializar el dispositivo");
            Application.Current.Dispatcher.Invoke(() => { BtnIniciar_Texto.Text = "Inicializando...";    });

            try
            {
                ctx = new Context(configuracion.uri);
                if (ctx == null)
                {
                    MessageBox.Show("No se ha podido crear el contexto IIO", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    Console.WriteLine("No se ha podido crear el contexto IIO");
                    return false;
                }

                ad7606 = ctx.find_device("ad7606-8");

                valores_str = ad7606.find_channel("voltage0", false).find_attribute("scale_available").read().Split(' ').ToList().Last();
                foreach (Channel chn in ad7606.channels)
                {
                    // Habilito los canales y pongo la escala máxima
                    chn.enable();
                    if (chn.id != "timestamp")
                    {
                        chn.find_attribute("scale").write(valores_str);
                    }
                }
                ctx.set_timeout(TIMEOUT_LECTURA);

                valores_str = ad7606.find_attribute("oversampling_ratio_available").read();
                if (valores_str.Split(' ').ToList().Contains(configuracion.Oversampling.ToString()))
                {
                    // El valor de Oversampling está entre los posibles
                    ad7606.find_attribute("oversampling_ratio").write(configuracion.Oversampling);
                }
                else
                {
                    // El valor de Oversampling NO está entre los posibles
                    MessageBox.Show("El valor figurado en Oversampling no es posible", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    return false;
                }

                //buffer = new IOBuffer(ad7606, Tamanobuffer);
            }

            catch (Exception ex)
            {
                MessageBox.Show("ERROR EN LA INICIALIZACIÓN DEL DISPOSITIVO. Excepción: " + ex.ToString(), "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }

            return true;

        }



        private bool Calibrar_ad7606()
        {
            const int INTENTOS = 7;
            IntPtr p_datos;
            long p_inc;
            long nsInicial;
            long nsFinal;
            int num_intentos = 1;
            bool Ha_habido_errores = true;
            int retraso = 300;
            int retraso_a_aplicar;

            Escribir_Log?.Invoke("Debug", "Se empieza a calibrar el dispositivo");
            while (Ha_habido_errores)
            {
                retraso_a_aplicar = retraso * num_intentos;
                try
                {
                    buffer?.Dispose(); // Destruyo buffers anteriores de posibles pasadas anteriores.
                    buffer = null;
                    Thread.Sleep(retraso_a_aplicar);             // Cada vez aplico más retraso
                    buffer = new IOBuffer(ad7606, TAMANOBUFFER);
                    Thread.Sleep(retraso_a_aplicar);
                    buffer.refill();
                    // Calculo el numero de muestras del bufer para que contenga el numero de segundos seleccionado en la configuración
                    p_datos = buffer.first(ad7606.channels[^1]);
                    p_inc = buffer.step();
                    nsInicial = Marshal.ReadInt64(p_datos);
                    p_datos = IntPtr.Add(p_datos, (int)(p_inc * (TAMANOBUFFER - 1)));
                    nsFinal = Marshal.ReadInt64(p_datos);
                    Tamanobuffer = (uint)(configuracion.SegundosBuffer * 1000000000 * TAMANOBUFFER / (nsFinal - nsInicial));
                    buffer?.Dispose();       // Se destruye para que coja el nuevo tamaño de muestra
                    buffer = null;
                    Thread.Sleep(retraso_a_aplicar);
                    buffer = new IOBuffer(ad7606, Tamanobuffer);
                    Ha_habido_errores = false;
                }
                catch (Exception ex)
                {
                    num_intentos += 1;
                    Ha_habido_errores = true;
                    if (num_intentos >= 5)
                    {
                        // Ya he realizado 5 intentos
                        MessageBox.Show("ERROR EN LA CALIBRACIÓN DEL DISPOSITIVO. Excepción: " + ex.ToString(), "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                        return false;
                    }
                }
            }
            return true;
        }





        void Procesocapturador_DoWork(CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    Leer_datos_continuos_ad7606();
                }
            }
            catch (OperationCanceledException)
            {
                // Cancelación normal
            }
            catch (Exception ex)
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    MessageBox.Show("Error: " + ex.Message);
                });
            }
        }





        private void Leer_datos_continuos_ad7606()
        {
            // Se encargará de realizar las medidas. De todas las medidas que vienen en el buffer de medidas, presenta en pantalla el valor de la medida de cada canal,
            // los trasladará a una funcion para que alimente la Cola. Las tensiones recibidas serán en formato milivoltios
            //int seg_ultima_tension;                         // Ultimo segundo en el que se comprobó la tension para corte o reposicion
            //int CadaXsegComprobarTension = 2;               // Cada cuantos segundos se comprueba la tension
            DateTime hora_inicio;
            double tiempoProcesoMedida = 0;
            double tiempoParada = 0;
            int num_errores = 0;

            Escribir_Log?.Invoke("Debug", "Se empiezan a capturar datos");
            hora_inicio = DateTime.Now;
            var comienzo_medida = Stopwatch.StartNew();
            while (ContinuarCapturando)
            {
                try
                {
                    comienzo_medida.Restart();
                    if (NO_TEST)
                    {
                        // Estado normal => No estoy haciendo test
                        buffer.refill();
                        Analizar_Medida();              // Con las medidas recibidas alimentará y controlará la cola. 
                    }
                    else
                    {
                        // Haciendo test. Las ondas en realidad las genero por código y no leo del AD7606
                        Tamanobuffer = 5000;    // Medio segundo
                        Analizar_Medida_Test();
                        Thread.Sleep(500);
                    }

                    Transformar_datos_instantaneos();           // Se adaptan los datos de la Cola_Medidas y se traslada a la variable Medidas, que es la que tratan los gráficos
                    Tratar_graficos();
                    num_errores = 0;
                }
                catch (Exception ex)
                {
                    num_errores += 1;
                    if (num_errores >= 5)
                    {
                        // Al quinto error restauro el buffer. Se ha podido quedar "pillado"
                        buffer?.Dispose();       // Se destruye para que coja el nuevo tamaño de muestra
                        Thread.Sleep(500);
                        buffer = new IOBuffer(ad7606, Tamanobuffer);
                        Thread.Sleep(500);
                    }
                    continue;
                }
            }
        }





        private void Analizar_Medida()
        {
            // Con las medidas recibidas alimentará y controlará la cola. 

            bool primeravez = false;
            
            if (Cola_Medidas.Count == 0)
            {
                // Cola sin datos (primera vez o despues de evento). Se prepara la lista para las listas de timestamp y canales 
                Resetear_Cola();
                primeravez = true;
            }

            // Traigo los datos del Timestamp
            Cola_Medidas[0] = Cola_Medidas[0].Concat(Leer_Medidas_Desde_Buffer(0)).ToList();

            // Traigo los datos de los canales
            foreach (int canal in configuracion.Canales)
            {
                Cola_Medidas[canal] = Cola_Medidas[canal].Concat(Leer_Medidas_Desde_Buffer(canal)).ToList();
            }


            // Puede que tenga en la cola mas datos de los necesarios, por haber datos antiguos (mayor de MilisegundosOnda). Limpio los elementos antiguos
            if ((Cola_Medidas[0].Count > 0) && (Cola_Medidas.Count > 0))
            {

                double UltimoNanosegundo = Cola_Medidas[0][^1];
                double NanoSegundosValidos = UltimoNanosegundo - (double)configuracion.MilisegundosOnda * 1000000;

                if (Cola_Medidas[0][0] < NanoSegundosValidos)
                {
                    // Hay valores que sobran en las colas
                    var pos = Cola_Medidas[0].FindIndex(0, x => x >= NanoSegundosValidos);
                    Cola_Medidas[0].RemoveRange(0, pos - 1);
                    foreach (int canal in configuracion.Canales)
                    {
                        Cola_Medidas[canal].RemoveRange(0, pos - 1);
                    }
                }
            }
        }




        private void Analizar_Medida_Test()
        {
            // FUNCION QUE SE EJECUTA CUANDO HAGO TEST. SOLO SE EJECUTA EN CASO DE TESTs
            // En configuracion figurar 2 segundos de medidas
            // Con las medidas recibidas puede que se dispare la ocurrencia de un evento, además alimentará y controlará la cola. 
            bool primeravez = false; 
            if (Cola_Medidas.Count == 0)
            {
                // Cola sin datos (primera vez o despues de evento). Se prepara la lista para las listas de timestamp y canales 
                Resetear_Cola();
            }

            /////////// Creo las ondas
            ClaseCreadorOndas Creador_Ondas = new ClaseCreadorOndas();
            double nanos_iniciales = 0;
            if (Cola_Medidas[0].Count == 0)
            {
                nanos_iniciales = 0;
                primeravez = true;
            }
            else
            {
                nanos_iniciales = Cola_Medidas[0][^1];
            }

            // Tengo en cuenta el Textbox TextBox_TEST para realizar acciones (variar la onda)
            // 1, 2, 3, 4, 5, 6, 7, 8 => genera eventos en el canal correspondiente
            // a, s, d, f, g, h, j, k => varia la señal para que se puedan ver variaciones del canal
            string opcion = "";
            // Dado que la captura se realiza en sergundo plano, se actualizan los controles mediante Invoke
            this.Dispatcher.Invoke(new Action(() => { opcion = TextBox_TEST.Text; }));

            switch (opcion)
            {
                case "1":

                    Creador_Ondas.Generar_Medidas_Con_Evento((int)Tamanobuffer, nanos_iniciales, 100, 50, 1);
                    break;
                case "2":
                    Creador_Ondas.Generar_Medidas_Con_Evento((int)Tamanobuffer, nanos_iniciales, 100, 50, 2);
                    break;
                case "3":
                    Creador_Ondas.Generar_Medidas_Con_Evento((int)Tamanobuffer, nanos_iniciales, 100, 50, 3);
                    break;
                case "4":
                    Creador_Ondas.Generar_Medidas_Con_Evento((int)Tamanobuffer, nanos_iniciales, 100, 50, 4);
                    break;
                case "5":
                    Creador_Ondas.Generar_Medidas_Con_Evento((int)Tamanobuffer, nanos_iniciales, 100, 50, 5);
                    break;
                case "6":
                    Creador_Ondas.Generar_Medidas_Con_Evento((int)Tamanobuffer, nanos_iniciales, 100, 50, 6);
                    break;
                case "7":
                    Creador_Ondas.Generar_Medidas_Con_Evento((int)Tamanobuffer, nanos_iniciales, 100, 50, 7);
                    break;
                case "8":
                    Creador_Ondas.Generar_Medidas_Con_Evento((int)Tamanobuffer, nanos_iniciales, 100, 50, 8);
                    break;
                case "a":
                    Creador_Ondas.Generar_Medidas_Con_Variacion((int)Tamanobuffer, nanos_iniciales, 100, 50, 1);
                    break;
                case "s":
                    Creador_Ondas.Generar_Medidas_Con_Variacion((int)Tamanobuffer, nanos_iniciales, 100, 50, 2);
                    break;
                case "d":
                    Creador_Ondas.Generar_Medidas_Con_Variacion((int)Tamanobuffer, nanos_iniciales, 100, 50, 3);
                    break;
                case "f":
                    Creador_Ondas.Generar_Medidas_Con_Variacion((int)Tamanobuffer, nanos_iniciales, 100, 50, 4);
                    break;
                case "g":
                    Creador_Ondas.Generar_Medidas_Con_Variacion((int)Tamanobuffer, nanos_iniciales, 100, 50, 5);
                    break;
                case "h":
                    Creador_Ondas.Generar_Medidas_Con_Variacion((int)Tamanobuffer, nanos_iniciales, 100, 50, 6);
                    break;
                case "j":
                    Creador_Ondas.Generar_Medidas_Con_Variacion((int)Tamanobuffer, nanos_iniciales, 100, 50, 7);
                    break;
                case "k":
                    Creador_Ondas.Generar_Medidas_Con_Variacion((int)Tamanobuffer, nanos_iniciales, 100, 50, 8);
                    break;
                default:
                    Creador_Ondas.Generar_Medidas((int)Tamanobuffer, nanos_iniciales, 100, 50);
                    break;
            }

            this.Dispatcher.Invoke(new Action(() => { TextBox_TEST.Text = ""; }));

            for (int i = 0; i < 9; i++)
            {
                Cola_Medidas[i] = Cola_Medidas[i].Concat(Creador_Ondas.Cola[i]).ToList(); ;
            }

            /////////// FIN de crear las ondas



            // Puede que tenga en la cola mas datos de los necesarios, por haber datos antiguos (mayor de TiempoCapturaEventos). Limpio los elementos antiguos
            if ((Cola_Medidas[0].Count > 0) && (Cola_Medidas.Count > 0))
            {

                double UltimoNanosegundo = Cola_Medidas[0][^1];
                double NanoSegundosValidos = UltimoNanosegundo - (double)configuracion.MilisegundosOnda * 1000000;

                if (Cola_Medidas[0][0] < NanoSegundosValidos)
                {
                    // Hay valores que sobran en las colas
                    var pos = Cola_Medidas[0].FindIndex(0, x => x >= NanoSegundosValidos);
                    Cola_Medidas[0].RemoveRange(0, pos - 1);
                    foreach (int canal in configuracion.Canales)
                    {
                        Cola_Medidas[canal].RemoveRange(0, pos - 1);
                    }
                }
            }
        }








        List<double> Leer_Medidas_Desde_Buffer(int indice)
        {
            // Desde el Buffer, trae a una lista de double los datos de un canal (1-8) o timestamp (0)
            // Devuelve las medidas en los milivoltios medidos por el AD7606. Esos milivoltios despues se traducen en un determinado valor de la variable medida
            List<double> medida = new List<double>();
            IntPtr p_datos, p_primero;
            double timestamp;
            double valor;
            double factor;
            long p_inc;
            int i;

            if ((indice < 0) || (indice > ad7606.channels.Count)) return null;
            p_inc = buffer.step();
            switch (indice)
            {
                case 0:
                    // Timestamp
                    p_primero = buffer.first(ad7606.channels[^1]);
                    for (i = 0; i < Tamanobuffer; i++)
                    {
                        p_datos = IntPtr.Add(p_primero, (int)(p_inc * i));
                        timestamp = Marshal.ReadInt64(p_datos);
                        medida.Add(timestamp);
                    }
                    break;
                default:
                    // Canal
                    factor = Convert.ToDouble(ad7606.channels[indice - 1].find_attribute("scale").read().Replace('.', ','));
                    p_primero = buffer.first(ad7606.channels[indice - 1]);
                    for (i = 0; i < Tamanobuffer; i++)
                    {
                        p_datos = IntPtr.Add(p_primero, (int)(p_inc * i));
                        valor = (double)Marshal.ReadInt16(p_datos);
                        // Aqui transformaré las medidas de RAW a milivoltios (de entero a float 64)
                        medida.Add(valor * factor);
                    }
                    break;
            }
            return medida;
        }





        private void Resetear_Cola()
        {
            // Se resetea la cola limpiando todos los datos. Suele pasar despues de haber exportado un evento o al principio
            // Puede que la funcion se ejecute al principio y las listas de los canales no existan 
            if (Cola_Medidas.Count == 9)
            {
                // Borrar elementos de las listas de medidas (liberar)
                for (int i = 0; i < 9; i++)
                {
                    Cola_Medidas[i].Clear();
                }
            }
            else
            {
                // Creo las sublistas para los datos de timespamp y los canales
                for (int i = 0; i < Cola_Medidas.Count; i++)
                {
                    // Borrar datos por si los hubiera
                    Cola_Medidas[i].Clear();
                }

                for (int i = Cola_Medidas.Count; i < 9; i++)
                {
                    // Por si acaso, por error o al principio, existireran menos de 9 listas para los datos
                    Cola_Medidas.Add(new List<double>());
                }
            }
        }







        private double CalcularValorCanal(int ch, double milivoltios)
        {
            // Transforma la tensión medida (en milivoltios) en el valor que se pretende medir. Por ejemplo en amperios o voltios."""
            double valor;
            if (configuracion.CanalesIntensidad.Contains(ch))
            {
                // Es un canal de intensidad. La transformación depende de la resistencia de shunt, conmutadores, etc....
                // ANTES DE CONSIDERAR EL OFFSET: valor = Math.Round(milivoltios * transformacionTensionReal[ch - 1] / (transformacionTensionIntensidad[ch - 1] * 1000), 3);
                valor = Math.Round((((milivoltios - configuracion.tension_central_entrada_ad7606 * 1000) * configuracion.transformacionTensionReal[ch - 1] / 1000) - configuracion.OffsetCanales[ch - 1]) / (configuracion.transformacionTensionIntensidad[ch - 1]), 3);
            }
            else
            {
                // Canal de tensión
                // ANTES DE CONSIDERAR EL OFFSET: valor = Math.Round(milivoltios * transformacionTensionReal[ch - 1] / 1000, 3);
                valor = Math.Round((((milivoltios - configuracion.tension_central_entrada_ad7606 * 1000) * configuracion.transformacionTensionReal[ch - 1] / 1000) - configuracion.OffsetCanales[ch - 1]), 3);
            }
            return valor;
        }






        private void CheckBox_CheckedChange(object sender, RoutedEventArgs e)
        {
            // Se ha pulsado uno de los checkbox de un canal
            if (Grafico != null)
            {
                CheckBox chkbox = sender as CheckBox;
                string canal = (string)chkbox?.Content;

                List<ScottPlot.Plottables.SignalXY> listPlotCambiar = Grafico.Plot.PlottableList.OfType<ScottPlot.Plottables.SignalXY>().Where(x => x.LegendText == canal).ToList();

                if (listPlotCambiar.Count > 0)
                {
                    listPlotCambiar[0].IsVisible = (bool)chkbox.IsChecked;
                    Grafico.Refresh();
                }

            }

        }








        private void CheckBoxEjes_CheckedChange(object sender, RoutedEventArgs e)
        {
            // Se ha pulsado el checkbox para que dibuje o no los ejes
            if (Grafico != null)
																															  
            {
                CheckBox chkbox = sender as CheckBox;
                foreach (ScottPlot.Plottables.VerticalLine plot in Grafico.Plot.PlottableList.OfType<ScottPlot.Plottables.VerticalLine>())
                {
                    plot.IsVisible = (bool)chkbox.IsChecked;
											  
                }

                foreach (ScottPlot.Plottables.HorizontalLine plot in Grafico.Plot.PlottableList.OfType<ScottPlot.Plottables.HorizontalLine>())
                {
                    plot.IsVisible = (bool)chkbox.IsChecked;
											  
                }
                Grafico.Refresh();
            }
        }





        private void CheckBoxPuntos_CheckedChange(object sender, RoutedEventArgs e)
        {
            // Se ha pulsado el checkbox para que dibuje los puntos
            if (Grafico != null)
            {
                CheckBox chkbox = sender as CheckBox;
                foreach (ScottPlot.Plottables.SignalXY plot in Grafico.Plot.PlottableList.OfType<ScottPlot.Plottables.SignalXY>())
                {
                    if ((bool)chkbox.IsChecked)
                    {
                        plot.MarkerStyle.Shape = MarkerShape.FilledCircle;
                        plot.MarkerStyle.Size = 5;
                        plot.MarkerStyle.FillColor = plot.LineColor;
                    }
                    else
                    {
                        plot.MarkerStyle.Shape = MarkerShape.FilledCircle;
                        plot.MarkerStyle.Size = 0;
                        plot.MarkerStyle.FillColor = plot.LineColor;
                    }
                }
                Grafico.Refresh();
            }
        }



        private void CheckBoxCoincideCero_CheckedChange(object sender, RoutedEventArgs e)
        {
            // Se ha pulsado el checkbox para que coincidan los ceros
            if (Grafico != null)
									   
            {
                CheckBox chkbox = sender as CheckBox;
                if ((bool)chkbox.IsChecked)
                {
                    // Aplico la regla de igualar los ceros
                    ScottPlot.AxisRules.SameValueRightLeftAxesY rule = new(
                            leftAxis: Grafico.Plot.Axes.Left,
                            rightAxis: Grafico.Plot.Axes.Right,
                            ySameValue: 0);

                    Grafico.Plot.Axes.Rules.Clear();
                    Grafico.Plot.Axes.Rules.Add(rule);
                }
                else
                {
                    // Quito la regla de igualar los ceros
                    Grafico.Plot.Axes.Rules.Clear();
                }
                Grafico.Refresh();
            }
							  
        }





        private void CheckBoxAutoescalaY_CheckedChange(object sender, RoutedEventArgs e)
        {
            // Se ha pulsado el checkbox para que coincidan los ceros
            if (Grafico != null)

            {
                CheckBox chkbox = sender as CheckBox;
                if ((bool)chkbox.IsChecked)
                {
                    // Cambio la variable para que el gráfico autoescale las graficas en Y
                    autoescalar_grafica_y = true;
                }
                else
                {
                    // Cambio la variable para que el gráfico no autoescale las graficas en Y
                    autoescalar_grafica_y = false;
                }
            }

        }






        private void Actualizar_estado_checkbox()
        {
            // Visualiza o no el estado de los checkbox, de acuerdo a los canales
            TextBlock_Ver.Visibility = Visibility.Visible;
            Borde_Ver.Visibility = Visibility.Visible;

            checkBoxCH1.Visibility = Visibility.Hidden;
            checkBoxCH2.Visibility = Visibility.Hidden;
            checkBoxCH3.Visibility = Visibility.Hidden;
            checkBoxCH4.Visibility = Visibility.Hidden;
            checkBoxCH5.Visibility = Visibility.Hidden;
            checkBoxCH6.Visibility = Visibility.Hidden;
            checkBoxCH7.Visibility = Visibility.Hidden;
            checkBoxCH8.Visibility = Visibility.Hidden;

            checkBoxEjes.Visibility = Visibility.Visible;
            checkBoxPuntos.Visibility = Visibility.Visible;
            if (configuracion.CanalesIntensidad.Count > 0)
            {
                checkBoxCoincideCero.Visibility = Visibility.Visible;
                checkBoxCoincideCero.IsChecked = true;
            }
            else
            {
                checkBoxCoincideCero.Visibility = Visibility.Hidden;
                checkBoxCoincideCero.IsChecked = false;
            }
            checkBoxAutoescalaY.Visibility = Visibility.Visible;
            int i = 1;
            string nombrecheckbox;
            CheckBox chkbox;

            foreach (ScottPlot.Plottables.SignalXY plot in Grafico.Plot.PlottableList.OfType<ScottPlot.Plottables.SignalXY>())
            {
                nombrecheckbox = "checkBoxCH" + i.ToString();
                chkbox = (CheckBox)this.FindName(nombrecheckbox);
                chkbox.Content = plot.LegendText;
                chkbox.Visibility = Visibility.Visible;
                chkbox.IsChecked = true;

                i++;
                if (i == 9) break;  // No se dará nunca, pero previene errores
            }
        }





        private void Tratar_graficos()
        {
            // Empiezo a crear las series de datos (plots) en el gráfico
            // Dado que la libreria no permite diferenciar las leyendas, si hay intensidades se crean leyendas customizadas y separadas para las inrtensidades y los voltajes.
            String texto;
            bool HayCanalesIntensidad;
            bool HayCanalesTension;
            ScottPlot.Plottables.SignalXY plotMedida;
            ScottPlot.Legend leyendaIZQ = new(Grafico.Plot);
            ScottPlot.Legend leyendaDCHA = new(Grafico.Plot);


            if ((Grafico.Plot.PlottableList.Count == 0) && (ContinuarCapturando))
            {
                // Los graficos no están creados por ser la primera vez que se está por aqui
                HayCanalesTension = true;
                // CREO LOS EJES Y LEYENDAS
                if (configuracion.CanalesIntensidad.Count > 0)
                {
                    // Hay canales de intensidad, entonces se crean los dos ejes y las dos leyendas. Intensidad a la izquierda y tensión a la derecha
                    HayCanalesIntensidad = true;
                    HayCanalesTension = false;
                    foreach (int canal in configuracion.Canales)
                    {
                        if (configuracion.CanalesIntensidad.Contains(canal)) { continue; }
                        else
                        {
                            HayCanalesTension = true;
                            break;
                        }

                    }

                    Grafico.Plot.Axes.Left.Label.Text = "Intensidad (A)";
                    Grafico.Plot.Axes.Left.Label.ForeColor = ScottPlot.Colors.Red;
                    Grafico.Plot.Legend.IsVisible = false;

                    leyendaIZQ = Grafico.Plot.Add.Legend();
                    leyendaIZQ.Alignment = Alignment.UpperLeft;
                    leyendaIZQ.DisplayPlottableLegendItems = false;         // No muestra las leyendas de cada señal (me mostraría todo de todas las graficas)
                    if (HayCanalesTension)
                    {
                        Grafico.Plot.Axes.Right.Label.Text = "Tensión (V)";
                        Grafico.Plot.Axes.Right.TickLabelStyle.IsVisible = true;
                        Grafico.Plot.Axes.Right.MajorTickStyle.Length = Grafico.Plot.Axes.Left.MajorTickStyle.Length;
                        Grafico.Plot.Axes.Right.MinorTickStyle.Length = Grafico.Plot.Axes.Left.MinorTickStyle.Length;
                        Grafico.Plot.Axes.Right.FrameLineStyle.IsVisible = true;
                        Grafico.Plot.Axes.Right.Label.ForeColor = ScottPlot.Colors.Green;
                        leyendaDCHA = Grafico.Plot.Add.Legend();
                        leyendaDCHA.Alignment = Alignment.UpperRight;
                        leyendaDCHA.DisplayPlottableLegendItems = false;         // No muestra las leyendas de cada señal (me mostraría todo de todas las graficas)
                    }
                    else
                    {
                        // Hay canales de intensidad y no hay canales de tension a la derecha
                        Grafico.Plot.Axes.Right.Label.Text = "";
                        Grafico.Plot.Axes.Right.TickLabelStyle.IsVisible = false;
                        Grafico.Plot.Axes.Right.MajorTickStyle.Length = 0;
                        Grafico.Plot.Axes.Right.MinorTickStyle.Length = 0;
                        Grafico.Plot.Axes.Right.FrameLineStyle.IsVisible = true;
                    }
                }
                else
                {
                    HayCanalesIntensidad = false;

                    Grafico.Plot.Axes.Right.Label.Text = "";
                    Grafico.Plot.Axes.Right.TickLabelStyle.IsVisible = false;
                    Grafico.Plot.Axes.Right.MajorTickStyle.Length = 0;
                    Grafico.Plot.Axes.Right.MinorTickStyle.Length = 0;
                    Grafico.Plot.Axes.Right.FrameLineStyle.IsVisible = true;

                    Grafico.Plot.Axes.Left.Label.Text = "Tensión (V)";
                    Grafico.Plot.Axes.Left.Label.ForeColor = ScottPlot.Colors.Red;
                    Grafico.Plot.Legend.IsVisible = false;

                    leyendaIZQ = Grafico.Plot.Add.Legend();
                    leyendaIZQ.Alignment = Alignment.UpperLeft;
                    leyendaIZQ.DisplayPlottableLegendItems = false;         // No muestra las leyendas de cada señal (me mostraría todo de todas las graficas)
                }
                // FIN DE CREAR LOS EJES Y LEYENDAS

                // CREO LOS PLOTS
                for (int i = 0; i < configuracion.CanalesDiferenciales.Count; i++)            // Recorro los canales diferenciales
                {
                    texto = "CH(" + configuracion.CanalesDiferenciales[i][0].ToString() + "-" + configuracion.CanalesDiferenciales[i][1].ToString() + ")";
                    plotMedida = Grafico.Plot.Add.SignalXY(Medidas[0], Medidas[configuracion.CanalesDiferenciales[i][0]]);
                    // Actualizo la lista de referencias de las graficas
                    IndiceMedidasGraficas.Add(configuracion.CanalesDiferenciales[i][0]);
                    plotMedida.Color = ColoresGraficas[configuracion.CanalesDiferenciales[i][0] - 1];
                    plotMedida.LegendText = texto;
                    plotMedida.LineWidth = 2;
                    if (configuracion.CanalesIntensidad.Contains(configuracion.CanalesDiferenciales[i][0]))
                    {
                        // Es un canal de intensidad.
                        plotMedida.Axes.YAxis = Grafico.Plot.Axes.Left;
                        leyendaIZQ.ManualItems.Add(new LegendItem()
                        {
                            LabelText = texto,
                            LineWidth = 2,
                            LineColor = plotMedida.LineColor,
                        });
                    }
                    else
                    {
                        if (HayCanalesIntensidad)
                        {
                            plotMedida.Axes.YAxis = Grafico.Plot.Axes.Right;        // Canal de tension que convive con canales de intensidad. Eje a la derecha
                            plotMedida.LinePattern = LinePattern.DenselyDashed;
                            leyendaDCHA.ManualItems.Add(new LegendItem()
                            {
                                LabelText = texto,
                                LineWidth = 2,
                                LineColor = plotMedida.LineColor,
                            });
                        }
                        else
                        {
                            plotMedida.Axes.YAxis = Grafico.Plot.Axes.Left;        // Canal de tension que NO convive con canales de intensidad. Eje a la izquierda
                            leyendaIZQ.ManualItems.Add(new LegendItem()
                            {
                                LabelText = texto,
                                LineWidth = 2,
                                LineColor = plotMedida.LineColor,
                            });
                        }
                    }
                }   // Fin de recorrer los canales diferenciales

                for (int i = 0; i < configuracion.Canales.Count; i++)                         // Recorro los canales
                {
                    bool tratarcanalindividual = true;

                    for (int j = 0; j < configuracion.CanalesDiferenciales.Count; j++)
                    {
                        if ((configuracion.Canales[i] == configuracion.CanalesDiferenciales[j][0]) || (configuracion.Canales[i] == configuracion.CanalesDiferenciales[j][1]))
                        {
                            tratarcanalindividual = false;
                            break;
                        }
                    }

                    if (tratarcanalindividual)
                    {
                        // El canal no es un canal diferencial y por lo tanto se debe tratar
                        texto = "CH" + configuracion.Canales[i].ToString();
                        plotMedida = Grafico.Plot.Add.SignalXY(Medidas[0], Medidas[configuracion.Canales[i]]);
                        // Actualizo la lista de referencias de las graficas
                        IndiceMedidasGraficas.Add(configuracion.Canales[i]);
                        plotMedida.Color = ColoresGraficas[configuracion.Canales[i] - 1];
                        plotMedida.LegendText = texto;
                        plotMedida.LineWidth = 2;

                        if (configuracion.CanalesIntensidad.Contains(configuracion.Canales[i]))
                        {
                            // Es un canal de intensidad.
                            plotMedida.Axes.YAxis = Grafico.Plot.Axes.Left;
                            leyendaIZQ!.ManualItems.Add(new LegendItem()
                            {
                                LabelText = texto,
                                LineWidth = 2,
                                LineColor = plotMedida.LineColor,
                            });
                        }
                        else
                        {
                            // Es un canal de tensión
                            if (HayCanalesIntensidad)
                            {
                                plotMedida.Axes.YAxis = Grafico.Plot.Axes.Right;        // Canal de tension que convive con canales de intensidad. Eje a la derecha
                                plotMedida.LinePattern = LinePattern.DenselyDashed;
                                leyendaDCHA!.ManualItems.Add(new LegendItem()
                                {
                                    LabelText = texto,
                                    LineWidth = 2,
                                    LineColor = plotMedida.LineColor,
                                });
                            }
                            else
                            {
                                plotMedida.Axes.YAxis = Grafico.Plot.Axes.Left;        // Canal de tension que NO convive con canales de intensidad. Eje a la izquierda
                                leyendaIZQ.ManualItems.Add(new LegendItem()
                                {
                                    LabelText = texto,
                                    LineWidth = 2,
                                    LineColor = plotMedida.LineColor,
                                });
                            }
                        }
                    }
                }   // Fin de recorrer los canales

                Grafico.Plot.Title($"Mediciones según configuración");

                ScottPlot.Plottables.HorizontalLine plotlineaHorizontal = Grafico.Plot.Add.HorizontalLine(0);
                plotlineaHorizontal.LineColor = ScottPlot.Colors.Red;
                plotlineaHorizontal.Axes.YAxis = Grafico.Plot.Axes.Left;

                if (Grafico.Plot.Axes.Right.Label.Text == "Tensión (V)")
                {
                    // Hay eje a la derecha para las tensiones porque conviven intensidades y voltajes
                    ScottPlot.Plottables.HorizontalLine plotlineaHorizontal2 = Grafico.Plot.Add.HorizontalLine(0);
                    plotlineaHorizontal2.LineColor = ScottPlot.Colors.Green;
                    plotlineaHorizontal2.Axes.YAxis = Grafico.Plot.Axes.Right;
                }
                Grafico.Plot.Axes.Link(Grafico, x: true, y: true);
                Grafico.Plot.Axes.Title.FullFigureCenter = true;
                Grafico.Plot.Axes.SetLimitsX(-0.1, 0.1 + (double)configuracion.MilisegundosOnda / 1000);
                Grafico.Plot.Axes.AutoScaleY();
                //Grafico.Plot.Axes.AutoScale();

                // fin de crear los graficos

                this.Dispatcher.Invoke(new Action(() => { Actualizar_estado_checkbox(); }));
                this.Dispatcher.Invoke(new Action(() => {   CheckBoxEjes_CheckedChange(checkBoxEjes, null);
                                                            CheckBoxPuntos_CheckedChange(checkBoxPuntos, null);
                                                        }));

                if (HayCanalesIntensidad && HayCanalesTension)
                {
                    this.Dispatcher.Invoke(new Action(() => { CheckBoxCoincideCero_CheckedChange(checkBoxCoincideCero, null);  }));
                }

                Grafico.Refresh();
                // Fin del paso la primera vez. Las proximas veces solametne se actualzian los gráficos
            }
            else
            {
                // Los gráficos ya existen, por lo tanto solamente se actualizan los datos
                // Actualizo los datos para los graficos de la lista de gráficos
                int index_datos_en_medidas = 0;
                List<ScottPlot.Plottables.SignalXY> listaPlots = Grafico.Plot.PlottableList.OfType<ScottPlot.Plottables.SignalXY>().ToList();

                if (listaPlots.Count > 0)
                {
                    for (int i = 0; i < listaPlots.Count; i++)
                    {
                        index_datos_en_medidas = IndiceMedidasGraficas[i];
                        var nuevaFuenteDeDatos = new ScottPlot.DataSources.SignalXYSourceDoubleArray(Medidas[0], Medidas[index_datos_en_medidas]);
                        listaPlots[i].Data = nuevaFuenteDeDatos;
                    }
                }
                if (autoescalar_grafica_y) Grafico.Plot.Axes.AutoScaleY();
                //Grafico.Plot.Axes.AutoScaleY();
                Grafico.Refresh();
            }
        }




        private void Transformar_datos_instantaneos()
        {
            // Es la función que desde los datos de la cola, transforma los datos:
            // Ajusta los tiempos, modificando los tiempos y referenciandolos al valor recibido como Origen.
            // Los deja como Microsegundos con precision de nanosegundos
            // Deja los datos diferenciales en su primer canal
            // Transformando los valores a su valor real(los transforma) dependiendo de las constantes de transformación
            // Todo los datos tratados pasan a estar en Medidas


            if (Medidas.Count == 0)
            {
                // Es la primera vez, tengo que reinicializar la lista
                for (int i = 0; i < 9; i++)
                {
                    Medidas.Add([]);
                }
            }


            // Traslado los datos de la Cola_Medidas a Medidas
            Medidas[0] = Cola_Medidas[0].ToArray();
            foreach (int canal in configuracion.Canales)
            {
                Medidas[canal] = Cola_Medidas[canal].ToArray();
            }

            // Ajusto los tiempos que vienen en nanosegundos. Queda como Segundos con precision de microsegundos
            // Los tiempos pasan a esstar en el rango de 0 a MilisegundosOnda (longitud del buffer mostrado)
            double nanos_origen = Medidas[0][0];
            for (int i = 0; i < Medidas[0].Length; i++)
            {
                Medidas[0][i] = Math.Round((Medidas[0][i] - nanos_origen) / 1000000000, 6);
            }


            // Transformo los valores
            double valordiferencial;
            for (int i = 0; i < Medidas[0].Length; i++)
            {
                foreach (int[] par in configuracion.CanalesDiferenciales)
                {
                    valordiferencial = Medidas[par[0]][i] - Medidas[par[1]][i];
                    valordiferencial = CalcularValorCanal(par[0], valordiferencial);
                    Medidas[par[0]][i] = valordiferencial;
                }

                bool tratarcanalindividual;
                foreach (int canal in configuracion.Canales)
                {
                    // Miro si hay algun canal que no este dentro de los diferenciales y haya que recoger sus datos
                    tratarcanalindividual = true;
                    foreach (int[] par in configuracion.CanalesDiferenciales)
                    {
                        if (par.Contains(canal))
                        {
                            // EL canal está en algún par diferencial
                            tratarcanalindividual = false;
                            break;
                        }
                    }
                    if (tratarcanalindividual)
                    {
                        Medidas[canal][i] = CalcularValorCanal(canal, Medidas[canal][i]);
                    }
                }
            }

        }



        /// <summary>
        /// Método para detener el proceso de captura en segundo plano y esperar a que se cierre. Si no se espera, a veces surgen errores al cerrar si a continuacion se borra el buffer y el proceso todavia no esta cerrado
        /// </summary>
        /// <param name="timeoutMilliseconds"></param>
        /// <returns></returns>
        public async Task DetenerYEsperarAsync_HiloCapturador(int timeoutMilliseconds = 5000)
        {
            if (_cts == null || procesocapturador == null)
                return;

            _cts.Cancel();

            try
            {
                // Esperar a que la tarea termine
                await procesocapturador.WaitAsync(TimeSpan.FromMilliseconds(timeoutMilliseconds));
            }
            catch (TimeoutException)
            {
                // Opcional: tomar medidas más drásticas. El hilo no respondió
                throw;
            }
            catch (OperationCanceledException)
            {
                //Console.WriteLine("Hilo cancelado (esperado)");
            }
            catch (Exception ex)
            {
                //Console.WriteLine($"Error en el hilo: {ex.Message}");
                throw;
            }
            finally
            {
                procesocapturador?.Dispose();
                _cts?.Dispose();
                _cts = null;
                procesocapturador = null;
            }
        }


    }
}