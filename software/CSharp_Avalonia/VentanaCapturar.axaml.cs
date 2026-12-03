#pragma warning disable CA1416
#pragma warning disable IDE0090
#pragma warning disable IDE0044
#pragma warning disable IDE0028

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;
using Avalonia.Logging;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HarfBuzzSharp;
using iio;
using Microsoft.VisualBasic;
using MsBox.Avalonia;
using MsBox.Avalonia.Enums;
using NumSharp;
using ScottPlot;
using ScottPlot.AxisRules;
using ScottPlot.Interactivity.UserActionResponses;
using SkiaSharp;
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using Tmds.DBus.Protocol;
using static System.Runtime.InteropServices.JavaScript.JSType;



using DateTime = System.DateTime;
//using Image = System.Windows.Controls.Image;
using String = string;



namespace Captura_Eventos_AD7606
{
    /// <summary>
    /// Lógica de interacción para MainWindow.xaml
    /// </summary>
    public partial class VentanaCapturar : UserControl
    {
        // ############ CONSTANTES ############
        const int TAMANOBUFFER = 8192;                                          // Tamaño del buffer (número de medidas leidas cada vez) para calibrar
        const bool NO_TEST = true;                                              // Para hacer test de ondas y pruebas
        const int TIEMPO_CALCULO_RMS_MSEG = 100;                                // Tiempo de la señal que se toma para el calculo del RMS. Milisegundos hacia atras
        const int TIEMPO_ANTERIOR_EN_MSEG_MIRAR_VARIACION = 100;                // Cuantos milisegiundos antes miro el estado de la señal para comprobar si ha habido variación
        const int TIMEOUT_LECTURA = 2000;                                       // Tiempo de espera para lectura del dispositivo. Si se supera se lanza excepcion
        

        // ############ VARIABLES GLOBALES ############
        private List<List<double>> Cola_Medidas = new List<List<double>>();                     // Cola que alamacena las medidas Pre y Post eventos
                                                                                                // La lista tiene listas para todos los canales, aunque algun canal esté vacio
                                                                                                // Datos de los muestreos de los canales (nanosegundos , CH1 (en milivoltios), CH2....)
        private List<List<double>> Cola_Medidas_Continua = new List<List<double>>();            // Contiene los datos de las medidas periodicas y continuas
                                                                                                // Periodicamente guarda el valor instantanero o RMS según configuración
        private string RutaArchivosConfiguracion = "";
        private string archivo_configuracion = "";                      // Guardo el archivo que se estableció en la configuración por si acaso se vuelve a configurar
        //private string RutaArchivosCapturas = "";
        private string UltimoEvento = "";
        private string RutaArchivosLogs = "";
        Context ctx;                                                    // Contexto de lectura 
        Device ad7606;                                                  // Dispositivo Ad7606
        IOBuffer buffer;                                                // Para facilitar la limpieza de la cola, necesito  capturar aproximadamente un segundo.
                                                                        // Al principio se hace una calibración para calcular cuantas muestras son un segundo, dependiendo de oversamplig y otros factores

        private bool ContinuarCapturando = false;                       // 
        private string Estado = "";                                     // EStado del programa puede ser "EVENTO", "MIDIENDO", "FIN-EVENTO", "CONTINUO"
        private string nombre_fichero_estados = "";                     // Nombre del archivo de eventos
        //private bool MostrarSigoVivo = true;                            // En el próximo paso por 5 minutos pasaré al log que sigo vivo
        private uint Tamanobuffer = 20000;                              // Tamaño del buffer (número de medidas leidas cada vez).    # (22000 = aproximadamente 1 segundo)
        
        double?[] ValoresCanales = [null, null, null, null, null, null, null, null];              // Cola con las tensiones de los canales para comprobar si hay variaciones

        private CancellationTokenSource? _cts;
        private Task? procesocapturador;
        private bool Proceso_parado = false;


        // ############ CONFIGURACIONES QUE SE LEEN DEL ARCHIVO CONFIG.INI ############
        public ConfiguracionMedidas configuracion;


        // ############ EVENTOS ############
        public event Action<string, string> Escribir_Log;                       // Para mandar mensajes al log, que gestiona MainWindow


        // ############ OTROS ############
        private readonly object _lock = new object();




        public VentanaCapturar()
        {
            InitializeComponent();
        }



        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            Establecer_Estado_Inicial_Controles();
            RutaArchivosConfiguracion = Directory.GetCurrentDirectory() + Path.DirectorySeparatorChar + "conf";
            RutaArchivosLogs = Directory.GetCurrentDirectory() + Path.DirectorySeparatorChar + "logs";
        }


        private async void Window_Unloaded(object sender, RoutedEventArgs e)
        {
            // Tareas al cerrar el control.
            // Lo implemento para cerrar el posible proceso en segundo plano.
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



        protected override async void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            // Tareas al cerrar el control.
            // Lo implemento para cerrar el posible proceso en segundo plano.
            // Paro proceso en segundo plano de captura por si estuviera en marcha

            Escribir_Log?.Invoke("Debug", "Se sale de capturar eventos");

            ContinuarCapturando = false;
            await DetenerYEsperarAsync_HiloCapturador();

            // Libero los recursos IIO
            try { buffer?.Dispose(); } catch { }
            try { ad7606 = null; } catch { }
            try { ctx?.Dispose(); } catch { }
            try { _cts?.Dispose(); } catch { }

            buffer = null;
            ctx = null;

            base.OnDetachedFromVisualTree(e);
        }


        private void Establecer_Estado_Inicial_Controles()
        {
            // Establece el estado inicial de los controles. Visibles o no.
            BtnIniciar.IsVisible = false;
            TextBlock_NombreParaArchivos.IsVisible = false;
            TextBox_NombreParaArchivos.IsVisible = false;
			TextBox_NombreParaArchivos.Text = "";
			
            BtnCapturarEventos.IsVisible = false;
			BtnCapturarEventos_Texto.Text = "Captura Eventos";
			BtnCapturarEventos_Imagen.Source = new Bitmap(AssetLoader.Open(new Uri("avares://Captura_Eventos_AD7606/Assets/Images/grabar_eventos.png")));
			
            BtnEvento.IsVisible = false;
			
            BtnCapturarContinuo.IsVisible = false;
			BtnCapturarContinuo_Texto.Text = "Captura Continua";
			BtnCapturarContinuo_Imagen.Source = new Bitmap(AssetLoader.Open(new Uri("avares://Captura_Eventos_AD7606/Assets/Images/grabar_continua.png")));
				
            TextBlock_Consola.IsVisible = false;
            Consola.IsVisible = false;
            BtnLimpiarConsola.IsVisible = false;
            //Consola.Text = "";

            TextBlock_Estado.IsVisible = false;
            TextBox_Estado.IsVisible = false;
            TextBox_Estado.Text = "";


            BtnVerUltimo.IsVisible = false;
            //BtnAbrirEventos.IsVisible = false;
        }




        private double CalcularValorCanal(int ch, double milivoltios)
        {
            // Transforma la tensión medida (en milivoltios) en el valor que se pretende medir. Por ejemplo en amperios o voltios.
            // La señal estará centrada en el valor que diga la configuracion dependiendo del tipo de placa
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



        
        private double CalcularValorCanal_ValoresCentrados(int ch, double milivoltios)
        {
            // Transforma la tensión medida (en milivoltios) en el valor que se pretende medir (Por ejemplo en amperios o voltios.).
            // Esta señal esta centrada en 0. Se utiliza al calculaar el RMS del estado de los canales.

            double valor;
            if (configuracion.CanalesIntensidad.Contains(ch))
            {
                // Es un canal de intensidad. La transformación depende de la resistencia de shunt, conmutadores, etc....
                // ANTES DE CONSIDERAR EL OFFSET: valor = Math.Round(milivoltios * transformacionTensionReal[ch - 1] / (transformacionTensionIntensidad[ch - 1] * 1000), 3);
                valor = Math.Round(((milivoltios  * configuracion.transformacionTensionReal[ch - 1] / 1000) - configuracion.OffsetCanales[ch - 1]) / (configuracion.transformacionTensionIntensidad[ch - 1]), 3);
            }
            else
            {
                // Canal de tensión
                // ANTES DE CONSIDERAR EL OFFSET: valor = Math.Round(milivoltios * transformacionTensionReal[ch - 1] / 1000, 3);
                valor = Math.Round(((milivoltios * configuracion.transformacionTensionReal[ch - 1] / 1000) - configuracion.OffsetCanales[ch - 1]), 3);
            }
            return valor;
        }




        private double CalcularTensionUmbral(int ch, double umbral)
        {
            // Calcula los umbrales, en milivoltios, de cada canal de acuerdo a lo configurado (por ejemplo en amperios). Para no tener que transformar cada medida, a la hora de calcular
            // lo umbrales miro la tensión correspondiente al umbral.Por ejemplo, un amperio puede ser una medida de 2 milivoltios.
            // Dado que las medidas del ad7606 me las da en milivoltios, la salida será en milivoltios"""
            double milivoltios;
            if (configuracion.CanalesIntensidad.Contains(ch))
            {
                // Es un canal de intensidad. La transformación depende de la resistencia de shunt, conmutadores, etc....
                // ANTES DE CONSIDERAR EL OFFSET: milivoltios = Math.Round((transformacionTensionIntensidad[ch - 1] * UmbralesEventos[ch - 1]) * 1000 / transformacionTensionReal[ch - 1], 3);
                milivoltios = Math.Round((((configuracion.transformacionTensionIntensidad[ch - 1] * umbral) + configuracion.OffsetCanales[ch - 1]) * 1000 / configuracion.transformacionTensionReal[ch - 1]) + configuracion.tension_central_entrada_ad7606 * 1000, 3);
            }
            else
            {
                // ANTES DE CONSIDERAR EL OFFSET: milivoltios = Math.Round((UmbralesEventos[ch - 1]) * 1000 / transformacionTensionReal[ch - 1], 3);
                milivoltios = Math.Round((((umbral) + configuracion.OffsetCanales[ch - 1]) * 1000 / configuracion.transformacionTensionReal[ch - 1]) + configuracion.tension_central_entrada_ad7606 * 1000, 3);
            }
            return milivoltios;
        }




        private double CalcularValorSalidaAD7606(int ch, double salida)
        {
            // Transforma el valor final (A o V) de un determinado canal en la salida del AD7606. Por ejemplo 1 amperio pueden ser 3,78 milivoltios
            double milivoltios;
            if (configuracion.CanalesIntensidad.Contains(ch))
            {
                // Es un canal de intensidad. La transformación depende de la resistencia de shunt, conmutadores, etc....
                milivoltios = Math.Round(((salida * (configuracion.transformacionTensionIntensidad[ch - 1]) + configuracion.OffsetCanales[ch - 1]) * 1000 / configuracion.transformacionTensionReal[ch - 1]), 3);
            }
            else
            {
                // Canal de tensión
                milivoltios = Math.Round(((salida + configuracion.OffsetCanales[ch - 1]) * 1000 / configuracion.transformacionTensionReal[ch - 1]), 3);
            }
            return milivoltios;



        }




        private double Calcular_rms_ultimos_valores_cola(List<List<double>> datos, int indice_inicial, int canal1, int? canal2)
        {
            /// Calcula el valor RMS de los últimos valores de los datos (con formato de la cola de array de arrays) de la diferencia del canal 1 - canal 2.
            /// Si canal2 fuera nulo NO se calculará el valor diferencial.
            /// Se toma la estrategia de medir el valor RMS de los últimos X ciclos (por defecto 10), contados hacia atras desde el indice figurado en el parametro de entrada[indice_inicial]
            
            double valordiferencial;
            double valor;
            double suma1 = 0;
            double suma2 = 0;

            int numero_ciclos_necesarios = (int)(((double)TIEMPO_CALCULO_RMS_MSEG / 1000) * Tamanobuffer / configuracion.SegundosBuffer);

            if (datos[canal1].Count < numero_ciclos_necesarios)
            {
                // No puedo calcularlo
                return 0;
            // rms = np.sqrt(np.mean(datos[canal1][indice_inicial - numero_ciclos_necesarios: indice_inicial]**2))
            }
            if (canal2 == null)
            {
                //valordiferencial = np.sqrt(np.mean(datos[canal1][indice_inicial - numero_ciclos_necesarios: indice_inicial] * *2))

                for (int i = indice_inicial - numero_ciclos_necesarios; i < indice_inicial; i++)
                {
                    valor = datos[canal1][i] - configuracion.tension_central_entrada_ad7606 * 1000;
                    suma1 += valor * valor;
                }
                valordiferencial = Math.Sqrt(suma1 / numero_ciclos_necesarios);
            }
            else
            {
                //valordiferencial = np.sqrt(np.mean(datos[canal1][indice_inicial - numero_ciclos_necesarios: indice_inicial] * *2)) - np.sqrt(np.mean(datos[canal2][indice_inicial - numero_ciclos_necesarios: indice_inicial] * *2))

                for (int i = indice_inicial - numero_ciclos_necesarios; i < indice_inicial; i++)
                {
                    double v1 = datos[canal1][i] - configuracion.tension_central_entrada_ad7606 * 1000;
                    double v2 = datos[(int)canal2][i] - configuracion.tension_central_entrada_ad7606 * 1000;

                    suma1 += v1 * v1;
                    suma2 += v2 * v2;
                }

                double rms1 = Math.Sqrt(suma1 / numero_ciclos_necesarios);
                double rms2 = Math.Sqrt(suma2 / numero_ciclos_necesarios);

                valordiferencial = rms1 - rms2;
            }
            return CalcularValorCanal_ValoresCentrados(canal1, valordiferencial);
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
            if (TopLevel.GetTopLevel(this) is MainWindow ventana)
            {
                // Accede a un control público o propiedad de MainWindow
                ventana.AreaPrincipal.Content = null;
                ventana.Resetear_botones();
            }
        }



        private async void BtnAbrirConfiguracion_Click(object sender, RoutedEventArgs e)
        {
            Escribir_Log?.Invoke("Debug", "Se entra en la ventana de configuracion desde la ventana de capturar");
            bool se_estaba_capturando = ContinuarCapturando;
            if (se_estaba_capturando)
            {
                // Se estaba capturando. Lo pauso
                ContinuarCapturando = false;            // Si se estaba capturando lo paro 
                TextBox_Estado.Text = "Esperando.....";
                Actualizar_consola("", false);
                Actualizar_consola("**** Se pausa la captura por entrar en configuración ***", true);
                Actualizar_consola("", false);
            }

            WindowConfiguracion wdwConfiguracion = new WindowConfiguracion(configuracion, archivo_configuracion);
            bool? resultado = await wdwConfiguracion.ShowDialog<bool?>(TopLevel.GetTopLevel(this) as Window);
            if (resultado == true)
            {
                configuracion = wdwConfiguracion.configuracion;                         // Traigo la configuracion
                archivo_configuracion = wdwConfiguracion.archivo_configuracion;         // Traigo el archivo donde se grabó (si se hizo) para tenerlo en cuenta si se vuelve a configurar
                Establecer_Estado_Inicial_Controles();
                BtnIniciar.IsVisible = true;

                // Paro proceso en segundo plano de captura por si estuviera en marcha
                ContinuarCapturando = false;
                await DetenerYEsperarAsync_HiloCapturador();
            }
            else
            {
                // Se ha salido son aceptar
                //Establecer_Estado_Controles();
                if (se_estaba_capturando)
                {
                    ContinuarCapturando = true;   // Si se estaba capturando lo vuelvo a retomar.
                    Actualizar_consola("", false);
                    Actualizar_consola("**** Se retoma la captura ***", true);
                    Actualizar_consola("", false);
                }
            }
        }



        private async void BtnIniciar_Click(object sender, RoutedEventArgs e)
        {
            // Ya se ha configurado y se inicia el proceso de captura
            BtnIniciar.IsVisible = false;
            TextBlock_Consola.IsVisible = true;
            Consola.IsVisible = true;
            BtnLimpiarConsola.IsVisible = true;
            TextBlock_Estado.IsVisible = true;
            TextBox_Estado.IsVisible = true;
            TextBox_Estado.Text = "Inicializando dispositivo AD7606 ............. ";
            Actualizar_consola("Inicializando dispositivo AD7606 .............", true);

            bool todo_ok = false;

            // Trabajo pesado aquí
            await Task.Run(async () =>
            {
                // Trabajo pesado aquí
                todo_ok = await Iniciar_ad7606();                 // Lo ejecuto en asincrono para que no cargue el proceso y se pueda actualizar la ventana 
            });


            if (todo_ok)
            {
                // Trabajo pesado aquí
                await Task.Run(async () =>
                {
                    // Trabajo pesado aquí
                    todo_ok = await Calibrar_ad7606();            // Lo ejecuto en asincrono para que no cargue el proceso y se pueda actualizar la ventana 
                });
                if (todo_ok)
                {
                    Establecer_Estado_Inicial_Controles();
                    TextBlock_Consola.IsVisible = true;
                    Consola.IsVisible = true;
                    BtnLimpiarConsola.IsVisible = true;
                    TextBlock_Estado.IsVisible = true;
                    TextBox_Estado.IsVisible = true;
                    TextBlock_NombreParaArchivos.IsVisible = true;
                    TextBox_NombreParaArchivos.IsVisible = true;
                    TextBox_NombreParaArchivos.IsEnabled = true;
                    BtnCapturarEventos.IsVisible = true;
                    BtnCapturarContinuo.IsVisible = true;
                    TextBox_Estado.Text = "Esperando.....";
                    Actualizar_consola("Finaliza la calibración", true);
                }
                else
                {
                    // No ha ido bien la calibración
                    TextBox_Estado.Text = "ERROR calibrando dispositivo AD7606.";
                    Actualizar_consola("ERROR calibrando dispositivo AD7606.", true);
                }
            }
            else
            {
                // No ha ido bien la inicialización
                TextBox_Estado.Text = "ERROR inicializando dispositivo AD7606.";
                Actualizar_consola("ERROR inicializando dispositivo AD7606.", true);
                BtnIniciar.IsVisible = true;
            }
        }


        public async Task<bool> Iniciar_ad7606()
        {
            string valores_str;
            Escribir_Log?.Invoke("Debug", "Se empieza a inicializar el dispositivo");
            try
            {
                // Libero los recursos IIO por si se ha vuelto por aqui por abrir de nuevo una configuracion
                try { buffer?.Dispose(); } catch { }
                try { ad7606 = null; } catch { }
                try { ctx?.Dispose(); } catch { }
                try { _cts?.Dispose(); } catch { }

                buffer = null;
                ctx = null;

                ctx = new Context(configuracion.uri);
                if (ctx == null)
                {
                    await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(async () =>
                    {
                        await MessageBoxManager.GetMessageBoxStandard("Error", "No se ha podido crear el contexto IIO", ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowWindowDialogAsync(TopLevel.GetTopLevel(this) as Window);
                    });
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
                    await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(async () =>
                    {
                        await MessageBoxManager.GetMessageBoxStandard("Error", "El valor figurado en Oversampling no es posible", ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowWindowDialogAsync(TopLevel.GetTopLevel(this) as Window);
                    });
                    return false;
                }

                //buffer = new IOBuffer(ad7606, Tamanobuffer);
            }

            catch (Exception ex)
            {
                // IMPORTANTE: Volver al hilo principal para mostrar el MessageBox. En Avalonia los MessageBox pertenecen al UI
                await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(async () =>
                {
                    await MessageBoxManager.GetMessageBoxStandard("Error", "ERROR EN LA INICIALIZACIÓN DEL DISPOSITIVO. Excepción: " + ex.ToString(), ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowWindowDialogAsync(TopLevel.GetTopLevel(this) as Window);
                });

                return false;
            }

            return true;
            
        }





        private async Task<bool> Calibrar_ad7606()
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

            Actualizar_consola("Se inicia la calibración", true);
            Escribir_Log?.Invoke("Debug", "Se empieza a calibrar el dispositivo");
            while (Ha_habido_errores)
            {
                retraso_a_aplicar = retraso * num_intentos;
                Dispatcher.UIThread.Invoke(() => { TextBox_Estado.Text = $"CALIBRANDO (Intento {num_intentos} / {INTENTOS}) ........ "; });
                try
                {
                    buffer?.Dispose(); // Destruyo buffers anteriores de posibles pasadas anteriores.
                    buffer = null;
                    await Task.Delay(retraso_a_aplicar);             // Cada vez aplico más retraso
                    buffer = new IOBuffer(ad7606, TAMANOBUFFER);
                    await Task.Delay(retraso_a_aplicar);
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
                    await Task.Delay(retraso_a_aplicar);
                    buffer = new IOBuffer(ad7606, Tamanobuffer);
                    Ha_habido_errores = false;
                }

                catch (Exception ex)
                {
                    num_intentos += 1; 
                    Ha_habido_errores = true;
                    if (num_intentos > INTENTOS)
                    {
                        // Ya he realizado 5 intentos
                        // IMPORTANTE: Volver al hilo principal para mostrar el MessageBox. En Avalonia los MessageBox pertenecen al UI
                        await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(async () =>
                        {
                            await MessageBoxManager.GetMessageBoxStandard("Error", $"ERROR EN LA CALIBRACIÓN DEL DISPOSITIVO. Excepción: " + ex.ToString(), ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowWindowDialogAsync(TopLevel.GetTopLevel(this) as Window);
                        });
                        return false;
                    }
                }
                
            }
            return true;
        }





        private async void BtnCapturarEventos_Click(object sender, RoutedEventArgs e)
        {
            if (configuracion.TipoMedida == "Eventos")
            {
                // En la configuracion se ha establecido el tipo de medida como Eventos
                if (!ContinuarCapturando)
                {
                    // NO se estaba capturando => Arrancar
                    if (TextBox_NombreParaArchivos.Text == "")
                    {
                        await MessageBoxManager.GetMessageBoxStandard("Selecciona nombre para las capturas", "Es necesario que selecciones un nombre para grabar las capturas realizadas (eventos)", ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Info).ShowWindowDialogAsync(TopLevel.GetTopLevel(this) as Window);
                        return;
                    }
                    else
                    {
                        ContinuarCapturando = true;
                        Escribir_Log?.Invoke("Debug", "Se solicita iniciar la captura");
                        // Actualizo aspecto de boton de capturar eventos
                        BtnCapturarEventos_Texto.Text = "Parar";
                        //BtnCapturarEventos.Background = new SolidColorBrush(Colors.Red);
                        BtnCapturarEventos_Imagen.Source = new Bitmap(AssetLoader.Open(new Uri("avares://Captura_Eventos_AD7606/Assets/Images/parar_grabar.png")));

                        TextBox_NombreParaArchivos.IsEnabled = false;
                        //TextBlock_Consola.IsVisible = true;
                        //Consola.IsVisible = true;
                        BtnEvento.IsVisible = true;
                        BtnCapturarContinuo.IsVisible = false;
                        //TextBox_Estado.Text = "Esperando.....";
                        //Consola.Text = "";


                        if (configuracion.GrabarEstadoCanales)
                        {
                            // Se comienza la creación del archivo de estados
                            nombre_fichero_estados = configuracion.ruta_capturas + Path.DirectorySeparatorChar + "ESTADOS_CANALES-" + TextBox_NombreParaArchivos.Text + '_' + DateTime.Now.ToString("dd'_'MM'_'yyyy'_'HH'_'mm'_'ss") + ".txt";
                            Escribir_Log?.Invoke("Info", $"Se guardará la captura de estados en el archivo: {nombre_fichero_estados}");
                            using (StreamWriter sw = System.IO.File.AppendText(nombre_fichero_estados))
                            {
                                string texto;
                                string cadena;
                                bool tratarcanalindividual;
                                texto = "Fecha y hora".PadRight(25);
                                foreach (int[] ParDiferencial in configuracion.CanalesDiferenciales)
                                {
                                    // Canales diferenciales
                                    //cadena = "";
                                    cadena = "CH(" + ParDiferencial[0].ToString() + "-" + ParDiferencial[1].ToString() + ")";
                                    if (configuracion.CanalesIntensidad.Contains(ParDiferencial[0]))
                                    {
                                        // Es un canal de intensidad
                                        cadena += " -[A]";
                                    }
                                    else
                                    {
                                        cadena += " -[V]";
                                    }
                                    texto += cadena.PadLeft(15);
                                }
                                foreach (int canal in configuracion.Canales)
                                {
                                    // Miro si hay algun canal que no este dentro de los diferenciales y pongo su cabecera
                                    tratarcanalindividual = true;
                                    foreach (int[] ParDiferencial in configuracion.CanalesDiferenciales)
                                    {
                                        // Canales diferenciales
                                        if (ParDiferencial.Contains(canal))
                                        {
                                            // EL canal está en algún par diferencial
                                            tratarcanalindividual = false;
                                            break;
                                        }
                                    }
                                    if (tratarcanalindividual)
                                    {
                                        //cadena = "";
                                        cadena = "CH" + canal.ToString();
                                        if (configuracion.CanalesIntensidad.Contains(canal))
                                        {
                                            // Es un canal de intensidad
                                            cadena += " -[A]";
                                        }
                                        else
                                        {
                                            cadena += " -[V]";
                                        }
                                        texto += cadena.PadLeft(15);
                                    }
                                }
                                sw.WriteLine(texto + "\n");
                                sw.Close();
                            }
                        }
                        Actualizar_consola("", false);
                        Actualizar_consola("**** Se inicia la captura ***", true);
                        Actualizar_consola("", false);

                        Estado = "MIDIENDO";

                        // Impido en la ventana cambiar de tarea
                        if (TopLevel.GetTopLevel(this) is MainWindow ventana)
                        {
                            ventana.es_posible_salir_tarea = false;
                        }

                        // Para no bloquear el programa por la demanda de la captura continua, se ejecutará la captura en segundo plano. 
                        if (procesocapturador != null && !procesocapturador.IsCompleted)
                            return;
                        Escribir_Log?.Invoke("Debug", "Se inicia el proceso de captura en segundo plano");
                        _cts = new CancellationTokenSource();
                        procesocapturador = Task.Run(() => Procesocapturador_Eventos_DoWork(_cts.Token));
                        //await procesocapturador;
                        //Leer_datos_ad7606();
                    }
                }
                else
                {
                    // Se estaba capturando => PARAR
                    // Paro proceso en segundo plano de captura
                    ContinuarCapturando = false;
                    await DetenerYEsperarAsync_HiloCapturador();
                    Escribir_Log?.Invoke("Debug", "Se para el proceso de captura en segundo plano");
                    // Impido en la ventana cambiar de tarea
                    if (TopLevel.GetTopLevel(this) is MainWindow ventana)
                    {
                        ventana.es_posible_salir_tarea = true;
                    }

                    // Actualizo aspecto de boton de capturar eventos
                    BtnCapturarEventos_Texto.Text = "Captura Eventos";
                    BtnCapturarEventos_Imagen.Source = new Bitmap(AssetLoader.Open(new Uri("avares://Captura_Eventos_AD7606/Assets/Images/grabar_eventos.png")));

                    BtnCapturarContinuo.IsVisible = true;
                    BtnEvento.IsVisible = false;
                    TextBox_NombreParaArchivos.IsEnabled = true;
                    TextBox_Estado.Text = "Esperando.....";
                    Actualizar_consola("", false);
                    Actualizar_consola("**** Se finaliza la captura ***", true);
                    Actualizar_consola("", false);
                }
            }
            else
            {
                // En la configuracion se establece la medida como continua
                await MessageBoxManager.GetMessageBoxStandard("Se pasa a medida continua", "La configuracion establece la medida como de tipo Continua. Se pasa a medida continua.", ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Info).ShowWindowDialogAsync(TopLevel.GetTopLevel(this) as Window);
                BtnCapturarContinuo_Click(null, null);
            }
        }





        private async void BtnCapturarContinuo_Click(object sender, RoutedEventArgs e)
        {
            if (!ContinuarCapturando)
            {
                // NO se estaba capturando => Arrancar
                if (TextBox_NombreParaArchivos.Text == "")
                {
                    await MessageBoxManager.GetMessageBoxStandard("Selecciona nombre para las capturas", "Es necesario que selecciones un nombre para grabar las capturas realizadas.", ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Info).ShowWindowDialogAsync(TopLevel.GetTopLevel(this) as Window);
                    return;
                }
                else
                {
                    ContinuarCapturando = true;
                    Escribir_Log?.Invoke("Debug", "Se solicita iniciar la captura continua");
                    // Actualizo aspecto de botones
                    BtnCapturarContinuo_Texto.Text = "Parar";
                    BtnCapturarContinuo_Imagen.Source = new Bitmap(AssetLoader.Open(new Uri("avares://Captura_Eventos_AD7606/Assets/Images/parar_grabar.png")));
                    BtnCapturarContinuo.IsVisible = false;  // De momento lo escondo

                    TextBox_NombreParaArchivos.IsEnabled = false;
                    BtnCapturarEventos.Opacity = 0;                     // Solo quito opacidad para que conserve el hueco

                    if (configuracion.GrabarVariaciones)
                    {
                        // Se comienza la creación del archivo de estados
                        nombre_fichero_estados = configuracion.ruta_capturas + Path.DirectorySeparatorChar + "ESTADOS_CANALES-" + TextBox_NombreParaArchivos.Text + '_' + DateTime.Now.ToString("dd'_'MM'_'yyyy'_'HH'_'mm'_'ss") + ".txt";
                        Escribir_Log?.Invoke("Info", $"Se guardará la captura de estados en el archivo: {nombre_fichero_estados}");
                        using (StreamWriter sw = System.IO.File.AppendText(nombre_fichero_estados))
                        {
                            string texto;
                            string cadena;
                            bool tratarcanalindividual;
                            texto = "Fecha y hora".PadRight(25);
                            foreach (int[] ParDiferencial in configuracion.CanalesDiferenciales)
                            {
                                // Canales diferenciales
                                cadena = "CH(" + ParDiferencial[0].ToString() + "-" + ParDiferencial[1].ToString() + ")";
                                //cadena = "";
                                if (configuracion.CanalesIntensidad.Contains(ParDiferencial[0]))
                                {
                                    // Es un canal de intensidad
                                    cadena += " -[A]";
                                }
                                else
                                {
                                    cadena += " -[V]";
                                }
                                texto += cadena.PadLeft(15);
                            }
                            foreach (int canal in configuracion.Canales)
                            {
                                // Miro si hay algun canal que no este dentro de los diferenciales y pongo su cabecera
                                tratarcanalindividual = true;
                                foreach (int[] ParDiferencial in configuracion.CanalesDiferenciales)
                                {
                                    // Canales diferenciales
                                    if (ParDiferencial.Contains(canal))
                                    {
                                        // EL canal está en algún par diferencial
                                        tratarcanalindividual = false;
                                        break;
                                    }
                                }
                                if (tratarcanalindividual)
                                {
                                    //cadena = "";
                                    cadena = "CH" + canal.ToString();
                                    if (configuracion.CanalesIntensidad.Contains(canal))
                                    {
                                        // Es un canal de intensidad
                                        cadena += " -[A]";
                                    }
                                    else
                                    {
                                        cadena += " -[V]";
                                    }
                                    texto += cadena.PadLeft(15);
                                }
                            }
                            sw.WriteLine(texto + "\n");
                            sw.Close();
                        }
                    }

                    Actualizar_consola(" ", false);
                    Actualizar_consola("**** Se inicia la captura continua ***", true);
                    Actualizar_consola(" ", false);

                    Estado = "CONTINUO";


                    // Impido en la ventana cambiar de tarea
                    if (TopLevel.GetTopLevel(this) is MainWindow ventana)
                    {
                        ventana.es_posible_salir_tarea = false;
                    }

                    // Para no bloquear el programa por la demanda de la captura continua, se ejecutará la captura en segundo plano. 
                    if (procesocapturador != null && !procesocapturador.IsCompleted)
                        return;
                    Escribir_Log?.Invoke("Debug", "Se inicia el proceso de captura en segundo plano");
                    _cts = new CancellationTokenSource();
                    procesocapturador = Task.Run(() => Procesocapturador_Continua_DoWork(_cts.Token));
                    //await procesocapturador;
                    //Leer_datos_ad7606();

                    // Como consecuencia del error citado en funcion: Descartar_valores_por_comportamiento_extraño()
                    // Espero para activar el boton de parar
                    int milis_sumar = ((int)(TAMANOBUFFER / Tamanobuffer) + 1) * configuracion.MilisegundosEntreMedidas;
                    await Task.Delay(milis_sumar);
                    // Actualizo aspecto de boton de capturar continua
                    BtnCapturarContinuo.IsVisible = true;
                }
            }
            else
            {
                // Se estaba capturando => PARAR
                // Paro proceso en segundo plano de captura
                ContinuarCapturando = false;
                Escribir_Log?.Invoke("Debug", "Se finaliza el proceso de captura en segundo plano");
                await DetenerYEsperarAsync_HiloCapturador();

                // Impido en la ventana cambiar de tarea
                if (TopLevel.GetTopLevel(this) is MainWindow ventana)
                {
                    ventana.es_posible_salir_tarea = true;
                }

                // Actualizo aspecto de boton de capturar continua
                BtnCapturarContinuo_Texto.Text = "Captura Continua";
                BtnCapturarContinuo_Imagen.Source = new Bitmap(AssetLoader.Open(new Uri("avares://Captura_Eventos_AD7606/Assets/Images/grabar_continua.png")));
                BtnCapturarEventos.Opacity = 1; 
                BtnEvento.IsVisible = false;
                TextBox_NombreParaArchivos.IsEnabled = true;
                TextBox_Estado.Text = "Esperando.....";
                Actualizar_consola("", false);
                Actualizar_consola("**** Se finaliza la captura continua ***", true);
                Actualizar_consola("", false);
                if (Cola_Medidas_Continua.Count() > 0)
                { 
                    configuracion.nanos_evento = Cola_Medidas_Continua[0][0]; 
                }
                else configuracion.nanos_evento = 0;

                if (Cola_Medidas_Continua.Count > 0)                    // Si ha ocurrido un error puede que no se haya leido nada y por tanto no se haya inicializado la variable 
                {
                    if (Cola_Medidas_Continua[0].Count > 0)             // Al parar la captura puede que los arrays de medidas tengan longitudes desiguales.
                    {
                        int menor;
                        menor = Cola_Medidas_Continua[0].Count;
                        for (int i = 1; i < 9; i++)
                        {
                            if ((Cola_Medidas_Continua[i].Count < menor) && (Cola_Medidas_Continua[i].Count != 0)) menor = Cola_Medidas_Continua[i].Count;
                        }

                        // Hay valores que sobran en las colas
                        for (int i = 0; i < 9; i++)
                        {
                            if (Cola_Medidas_Continua[i].Count > menor)
                            {
                                Cola_Medidas_Continua[i].RemoveRange(menor - 1, Cola_Medidas_Continua[i].Count - menor);
                            }
                        }
                    }

                    Descartar_valores_por_comportamiento_extraño();
                    Exportar_Evento_NPZ();
                }
                Resetear_Cola();
                Resetear_Cola_Medidas_Continua();
            }
        }





        private void Descartar_valores_por_comportamiento_extraño()
        {
            // En medidas continuas
            // Por motivos que no alcanzo a ver, y despues de mil pruebas, los nanos almacenados en las primeras medidas parece como si pertenecieran a medidas previas
            // parece como si el buffer fuera circular y se siguieran midiendo valores de medidas anteriores


            // Descartando valores pero se acorta tiempo de captura y da mala sensación
            if (TAMANOBUFFER > Tamanobuffer)
            {
                int veces = (int)(TAMANOBUFFER / Tamanobuffer) + 1;
                if (veces < Cola_Medidas_Continua[0].Count)
                {

                    for (int i = 0; i < 9; i++)
                    {
                        if (Cola_Medidas_Continua[i].Count > veces) Cola_Medidas_Continua[i].RemoveRange(0, veces);
                    }
                }
            }

            if (Cola_Medidas_Continua.Count() > 0)
            {
                configuracion.nanos_evento = Cola_Medidas_Continua[0][0];
            }
            else configuracion.nanos_evento = 0;
        }






        async void Procesocapturador_Eventos_DoWork(CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    Leer_datos_ad7606();
                }
            }
            catch (OperationCanceledException)
            {
                // Cancelación normal
            }
            catch (Exception ex)
            {
                await MessageBoxManager.GetMessageBoxStandard("Error", "Error: " + ex.Message, ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowWindowDialogAsync(TopLevel.GetTopLevel(this) as Window);
            }
        }



        async void Procesocapturador_Continua_DoWork(CancellationToken token)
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
                await MessageBoxManager.GetMessageBoxStandard("Error", "Error: " + ex.Message, ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowWindowDialogAsync(TopLevel.GetTopLevel(this) as Window);
            }
        }



        private async void Leer_datos_ad7606()
        {
            // Se encargará de leer la secuencia de medidas. Tratará alguna particularidad y con los valores,
            // los trasladará a una funcion para que alimente la Cola. Las tensiones recibidas serán en formato milivoltios
            int seg_ultima_tension;                         // Ultimo segundo en el que se comprobó la tension para corte o reposicion
            int CadaXsegComprobarTension = 2;               // Cada cuantos segundos se comprueba la tension
            DateTime hora_inicio;
            int seg_actual;
            int error = 0;
            int num_errores = 0;

            ValoresCanales = [null, null, null, null, null, null, null, null];
            seg_ultima_tension = DateTime.Now.Second;
            hora_inicio = DateTime.Now;
            

            while (ContinuarCapturando)
            {
                Mostrar_senal_vida(hora_inicio);
                try
                {
                    if (NO_TEST)
                    {
                        // Estado normal => No estoy haciendo test
                        error = 1;
                        buffer.refill();
                        error = 2;
                        Analizar_Medida();
                    }
                    else
                    {
                        // Haciendo test. Las ondas en realidad las genero por código y no leo del AD7606
                        Thread.Sleep(2000);
                        Tamanobuffer = 20000;
                        Analizar_Medida_Test();
                    }
                    error = 3;
                    if (configuracion.GrabarEstadoCanales)
                    {
                        // Periodicamente (cada X segundos para no cargar demasiado) se debe comprobar tension
                        seg_actual = DateTime.Now.Second;
                        if ((seg_actual >= (seg_ultima_tension + CadaXsegComprobarTension) % 60))
                        {
                            seg_ultima_tension = seg_actual;
                            // Han pasado dos segundos, debo comprobar la tension para ver si hay corte
                            Tratar_estado_canales();
                        }
                    }
                    num_errores = 0;
                }
                catch (Exception ex)
                {
                    num_errores += 1;
                    if (num_errores >= 5)
                    {
                        // Al quinto error restauro el buffer. Se ha podido quedar "pillado"
                        buffer?.Dispose();       // Se destruye para que coja el nuevo tamaño de muestra
                        await Task.Delay(200);
                        buffer = new IOBuffer(ad7606, Tamanobuffer);
                        await Task.Delay(200);
                    }
                    Actualizar_consola($"Ha ocurrido un error y no se han podido leer datos desde el dispositivo. Error: {error}.  Intento: {num_errores}. Excepcion: {ex.Message}", true);
                    continue;
                }
            }
        }





        private async void Leer_datos_continuos_ad7606()
        {
            // Se encargará de realizar las medidas. De todas las medidas que vienen en el buffer de medidas, presenta en pantalla el valor de la medida de cada canal,
            // los trasladará a una funcion para que alimente la Cola. Las tensiones recibidas serán en formato milivoltios
            //int seg_ultima_tension;                         // Ultimo segundo en el que se comprobó la tension para corte o reposicion
            //int CadaXsegComprobarTension = 2;               // Cada cuantos segundos se comprueba la tension
            DateTime hora_inicio;
            double tiempoProcesoMedida = 0;
            double tiempoParada = 0;
            int num_errores = 0;

            ValoresCanales = [ null, null, null, null, null, null, null, null ];
            //seg_ultima_tension = DateTime.Now.Second;
            
            //hora_inicio = DateTime.Now;

            int milis_sumar = ((int)(TAMANOBUFFER / Tamanobuffer) + 1) * configuracion.MilisegundosEntreMedidas;
            hora_inicio = DateTime.Now.AddMilliseconds(milis_sumar);         // Como consecuencia del error citado en funcion: Descartar_valores_por_comportamiento_extraño()
            //float comienzo_medida = 0;
            var comienzo_medida = Stopwatch.StartNew();
            while (ContinuarCapturando)
            {
                try
                {
                    comienzo_medida.Restart();
                    Mostrar_senal_vida(hora_inicio);
                    buffer.refill();
                    Tratar_estado_canales_medida_continua();

                    tiempoProcesoMedida = comienzo_medida.Elapsed.TotalMilliseconds;
                    tiempoParada = configuracion.MilisegundosEntreMedidas - tiempoProcesoMedida;

                    if (tiempoParada > 0)
                    {
                        Thread.Sleep((int)(tiempoParada));
                    }
                    else
                    {
                        Actualizar_consola($"Advertencia: No se puede esperar para el siguiente muestreo. " +
                                            $"El procesamiento de la medida tardó {tiempoProcesoMedida:F3} seg. " +
                                            $"(> {configuracion.MilisegundosEntreMedidas} mseg.)", true);
                    }
                    num_errores = 0;
                }
                catch (Exception ex)
                {
                    num_errores += 1;
                    if (num_errores >= 5)
                    {
                        // Al quinto error restauro el buffer. Se ha podido quedar "pillado"
                        buffer?.Dispose();       // Se destruye para que coja el nuevo tamaño de muestra
                        await Task.Delay(200);
                        buffer = new IOBuffer(ad7606, Tamanobuffer);
                        await Task.Delay(200);
                    }
                    Actualizar_consola($"Ha ocurrido un error y no se han podido leer datos desde el dispositivo. Intento: {num_errores}. Excepcion: {ex.Message}", true);
                    continue;
                }
            }
        }





        private void Mostrar_senal_vida(DateTime inicio)
        {
            // Simplemente se muestra una señal de vida en pantalla durante la captura.
            // De esta mandera no se dará la sensación de que el sistema esta colgado

            TimeSpan intervalo = (DateTime.Now - inicio);
            if (intervalo > TimeSpan.Zero)
            {
                string texto = intervalo.ToString(@"hh\:mm\:ss");

                //TextBox_Estado.Text = Estado + " ............. " + timeInterval;
                // Dado que la captura se realiza en sergundo plano, se actualizan los controles mediante Invoke
                try { Dispatcher.UIThread.Invoke(new Action(() => { TextBox_Estado.Text = Estado + " ............. " + texto; })); } catch { } // Gestiono excepciones para que no salten al cerrar por no hacer acabado el hilo
            }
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




        private void Resetear_Cola_Medidas_Continua()
        {
            // Se resetea la cola limpiando todos los datos. Suele pasar despues de haber exportado un evento o al principio
            // Puede que la funcion se ejecute al principio y las listas de los canales no existan 
            if (Cola_Medidas_Continua.Count == 9)
            {
                // Borrar elementos de las listas de medidas (liberar)
                for (int i = 0; i < 9; i++)
                {
                    Cola_Medidas_Continua[i].Clear();
                }
            }
            else
            {
                // Creo las sublistas para los datos de timespamp y los canales
                for (int i = 0; i < Cola_Medidas_Continua.Count; i++)
                {
                    // Borrar datos por si los hubiera
                    Cola_Medidas_Continua[i].Clear();
                }

                for (int i = Cola_Medidas_Continua.Count; i < 9; i++)
                {
                    // Por si acaso, por error o al principio, existireran menos de 9 listas para los datos
                    Cola_Medidas_Continua.Add(new List<double>());
                }
            }
        }





        private void Actualizar_consola(string texto, bool hora)
        {
            // Actualización del control de Consola desde el proceso en segundo plano. Por tanto, se llama a invoke
            if (hora)
            {
                Dispatcher.UIThread.Invoke(new Action(() => {
                    Consola.Text += DateTime.Now.ToString("HH':'mm':'ss => ") + texto + Environment.NewLine;
                    Consola.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault().ScrollToEnd();
                }));
            }
            else
            {
                Dispatcher.UIThread.Invoke(new Action(() => {
                    Consola.Text += texto + Environment.NewLine;
                    Consola.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault().ScrollToEnd();
                }));
            }

        }




        private void Analizar_Medida()
        {
            // Con las medidas recibidas puede que se dispare la ocurrencia de un evento, además alimentará y controlará la cola. 
            if (Cola_Medidas.Count == 0)
            {
                // Cola sin datos (primera vez o despues de evento). Se prepara la lista para las listas de timestamp y canales 
                Resetear_Cola();
            }

            // Traigo los datos del Timestamp
            Cola_Medidas[0] = Cola_Medidas[0].Concat(Leer_Medidas_Desde_Buffer(0)).ToList();

            // Traigo los datos de los canales
            foreach (int canal in configuracion.Canales)
            {
                Cola_Medidas[canal] = Cola_Medidas[canal].Concat(Leer_Medidas_Desde_Buffer(canal)).ToList();
            }


            if (Estado == "EVENTO-FORZADO")
            {
                // Se ha forzado un evento, simplemente recojo los nanoegundos a los que ocurre (final de la cola) y cambio estado
                configuracion.nanos_evento = Cola_Medidas[0][^1];

                // Puede que tenga en la cola mas datos de los necesarios, por haber datos antiguos (mayor de TiempoCapturaEventos). Limpio los elementos antiguos
                if (Cola_Medidas[0].Count > 0)
                {
                    // Solo se hace si ya hay datos en la cola (puede venir de un postevento y por tanto se ha reseteado la cola)
                    double UltimoNanosegundo = configuracion.nanos_evento;
                    double NanoSegundosValidos = UltimoNanosegundo - (double)configuracion.TiempoCapturaEventos * 1000;

                    if (Cola_Medidas[0][0] < NanoSegundosValidos)
                    {
                        // Hay valores que sobran en las colas
                        var pos = Cola_Medidas[0].FindIndex(0, x => x >= NanoSegundosValidos);
                        Cola_Medidas[0].RemoveRange(0, pos - 1);
                        foreach (int canal in configuracion.Canales)
                        {
                            Cola_Medidas[canal].RemoveRange(0, pos - 1);
                        }
                        // TEST
                        // Actualizar_consola(string.Format("Se han borrado Elementos. Timestamp ahora en la cola: {0:n0}", UltimoNanosegundo - Cola_Medidas[0][0]));
                        // Actualizar_consola(string.Format("Se han borrado Elementos. Elementos ahora en la cola: {0:n0}", Cola_Medidas[0].Count));
                    }
                }

                Estado = "EVENTO";
                Actualizar_consola("+++++ FORZADO EVENTO.", true);
                Escribir_Log?.Invoke("Info", "+++++ FORZADO EVENTO.");
                //Consola.Text += "====> FORZADO EVENTO." + Environment.NewLine;
            }

            if (Estado == "EVENTO")
            {

                if (configuracion.TiempoCapturaPostEventos > 0)
                {
                    // Se ha especificado tiempo Post Evento => Grabo un tiempo fijo despues del evento
                    // Analizo si he llenado la cola con Evento y PostEvento        
                    if (Cola_Medidas[0][^1] >= (Cola_Medidas[0][0] + ((double)configuracion.TiempoCapturaEventos + (double)configuracion.TiempoCapturaPostEventos) * 1000))
                    {
                        // Se ha completado la cola. Puede que haya mas datos de la cuenta. Se podría limpiar la Cola
                        Actualizar_consola("----- FIN DEL EVENTO.", true);
                        Exportar_Evento_NPZ();
                        // Vaciar la cola y cambiar estado
                        Resetear_Cola();
                        Estado = "MIDIENDO";
                    }
                }
                else
                {
                    // Tiempo Post Evento es 0 => Grabo hasta que cese el evento (trigger)
                    if (HaCesadoEvento())
                    {
                        // Ha cesado el evento (señal de trigger)
                        Actualizar_consola("----- FIN DEL EVENTO (HA CESADO EL EVENTO).", true);
                        Exportar_Evento_NPZ();
                        // Vaciar la cola y cambiar estado
                        Resetear_Cola();
                        Estado = "MIDIENDO";
                    }
                }

            }

            if (Estado == "MIDIENDO")
            {
                if (Cola_Medidas[0].Count > 0)
                {
                    // Solo se hace si ya hay datos en la cola (puede venir de un postevento y por tanto se ha reseteado la cola)
                    if (SeSobrepasanUmbrales()) Estado = "EVENTO";
                }
                double UltimoNanosegundo;
                if (Estado == "EVENTO")
                {
                    // Si estoy iniciando un evento borraré los datos antiguos (mayor de TiempoCapturaEventos) tomando como ultimo la ocurrencia del evento
                    UltimoNanosegundo = configuracion.nanos_evento;
                }
                else
                {
                    // Si no estoy en evento borraré los datos antiguos (mayor de TiempoCapturaEventos) 
                    UltimoNanosegundo = Cola_Medidas[0][^1];
                }

                // Puede que tenga en la cola mas datos de los necesarios, por haber datos antiguos (mayor de TiempoCapturaEventos). Limpio los elementos antiguos
                if ((Cola_Medidas[0].Count > 0) && (Cola_Medidas.Count > 0))
                {
                    double NanoSegundosValidos = UltimoNanosegundo - (double)configuracion.TiempoCapturaEventos * 1000;

                    if (Cola_Medidas[0][0] < NanoSegundosValidos)
                    {
                        // Hay valores que sobran en las colas
                        var pos = Cola_Medidas[0].FindIndex(0, x => x >= NanoSegundosValidos);
                        Cola_Medidas[0].RemoveRange(0, pos - 1);
                        foreach (int canal in configuracion.Canales)
                        {
                            Cola_Medidas[canal].RemoveRange(0, pos - 1);
                        }
                        // TEST
                        // Actualizar_consola(string.Format("Se han borrado Elementos. Timestamp ahora en la cola: {0:n0}", UltimoNanosegundo - Cola_Medidas[0][0]));
                        // Actualizar_consola(string.Format("Se han borrado Elementos. Elementos ahora en la cola: {0:n0}", Cola_Medidas[0].Count));
                    }
                }

                
            }
        }




        private void Analizar_Medida_Test()
        {
            // FUNCION QUE SE EJECUTA CUANDO HAGO TEST. SOLO SE EJECUTA EN CASO DE TESTs
            // En configuracion figurar 2 segundos de medidas
            // Con las medidas recibidas puede que se dispare la ocurrencia de un evento, además alimentará y controlará la cola. 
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
            }
            else
            {
                nanos_iniciales = Cola_Medidas[0][^1];
            }

            Creador_Ondas.Generar_Medidas((int)Tamanobuffer, nanos_iniciales);

            // Tengo en cuenta el Textbox TextBox_TEST para realizar acciones (variar la onda)
            // 1, 2, 3, 4, 5, 6, 7, 8 => genera eventos en el canal correspondiente
            // a, s, d, f, g, h, j, k => varia la señal para que se puedan ver variaciones del canal
            string opcion = "";
            // Dado que la captura se realiza en sergundo plano, se actualizan los controles mediante Invoke
            Dispatcher.UIThread.Invoke(new Action(() => { opcion = TextBox_TEST.Text; }));
            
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

            Dispatcher.UIThread.Invoke(new Action(() => { TextBox_TEST.Text = ""; }));

            for (int i = 0; i < 9; i++)
            {
            Cola_Medidas[i] = Cola_Medidas[i].Concat(Creador_Ondas.Cola[i]).ToList(); ;
            }
            /////////// FIN de crear las ondas


            if (Estado == "EVENTO-FORZADO")
            {
                // Se ha forzado un evento, simplemente recojo los nanoegundos a los que ocurre (final de la cola) y cambio estado
                configuracion.nanos_evento = Cola_Medidas[0][^1];
                Estado = "EVENTO";
                Actualizar_consola("+++++ FORZADO EVENTO.", true);
                //Consola.Text += "====> FORZADO EVENTO." + Environment.NewLine;
            }

            if (Estado == "EVENTO")
            {
                // Analizo si he llenado la cola con Evento y PostEvento        
                if (Cola_Medidas[0][^1] >= (Cola_Medidas[0][0] + ((double)configuracion.TiempoCapturaEventos + (double)configuracion.TiempoCapturaPostEventos) * 1000))
                {
                    // Se ha completado la cola. Puede que haya mas datos de la cuenta. Se podría limpiar la Cola
                    Actualizar_consola("----- FIN DEL EVENTO.", true);
                    Exportar_Evento_NPZ();
                    // Vaciar la cola y cambiar estado
                    Resetear_Cola();
                    Estado = "MIDIENDO";
                }

            }

            if (Estado == "MIDIENDO")
            {
                // Puede que tenga en la cola mas datos de los necesarios, por haber datos antiguos (mayor de TiempoCapturaEventos). Limpio los elementos antiguos
                if ((Cola_Medidas[0].Count > 0) && (Cola_Medidas.Count > 0))
                {

                    double UltimoNanosegundo = Cola_Medidas[0][^1];
                    double NanoSegundosValidos = UltimoNanosegundo - (double)configuracion.TiempoCapturaEventos * 1000;

                    if (Cola_Medidas[0][0] < NanoSegundosValidos)
                    {
                        // Hay valores que sobran en las colas
                        var pos = Cola_Medidas[0].FindIndex(0, x => x >= NanoSegundosValidos);
                        Cola_Medidas[0].RemoveRange(0, pos - 1);
                        foreach (int canal in configuracion.Canales)
                        {
                            Cola_Medidas[canal].RemoveRange(0, pos - 1);
                        }
                        // TEST
                        // Actualizar_consola(string.Format("Se han borrado Elementos. Timestamp ahora en la cola: {0:n0}", UltimoNanosegundo - Cola_Medidas[0][0]));
                        // Actualizar_consola(string.Format("Se han borrado Elementos. Elementos ahora en la cola: {0:n0}", Cola_Medidas[0].Count));
                    }
                }

                if (Cola_Medidas[0].Count > 0)
                {
                    // Solo se hace si ya hay datos en la cola (puede venir de un postevento y por tanto se ha reseteado la cola)
                    if (SeSobrepasanUmbrales()) Estado = "EVENTO";
                }
            }
        }





        private bool SeSobrepasanUmbrales()
        {
            // Analiza si en los datos recibidos (buffer, aunque para no complicar el codigo lo hago de toda la cola) se sobrepasan los umbrales
            // y por lo tanto se despierta un evento.
            bool SehaSobrepasadoUmbral = false;
            double UmbralSuperior;
            double UmbralInferior;
            double max;
            double min;
            String cadena;
            List<double> valoresdiferenciales = new List<double>();

            // Se empiezan tratando los pares diferenciales
            foreach (int[] ParDiferencial in configuracion.CanalesDiferenciales)
            {
                UmbralSuperior = CalcularTensionUmbral(ParDiferencial[0], configuracion.UmbralesEventos[ParDiferencial[0] - 1]);
                UmbralInferior = CalcularTensionUmbral(ParDiferencial[0], (-1) * configuracion.UmbralesEventos[ParDiferencial[0] - 1]);

                // En vez de recorrer los valores para calcular los valores diferencias, hago resta de los valores en las listas de los canales
                valoresdiferenciales = Cola_Medidas[ParDiferencial[0]].Zip(Cola_Medidas[ParDiferencial[1]], (a, b) => a - b).ToList();          // Se restan los valores de ambas listas
                
                max = valoresdiferenciales.Max();
                min = valoresdiferenciales.Min();

                if ((max > UmbralSuperior) || (min < UmbralInferior))
                {
                    // El par diferencial de la medida analizada sobrepasa su umbral de valor instantaneo
                    int indiceSobrepasa;
                    if (max > UmbralSuperior)
                    {
                        //indiceSobrepasa = valoresdiferenciales.IndexOf(max);                                 // Encuentra el máximo. Rapido pero poco preciso el punto del evento
                        indiceSobrepasa = valoresdiferenciales.FindIndex(v => v > UmbralSuperior);           // Encuentra el punto exacto en el que se sobrepasa el umbral. Mas lento.
                    }
                    else
                    {
                        //indiceSobrepasa = valoresdiferenciales.IndexOf(min);                                 // Encuentra el máximo. Rapido pero poco preciso el punto del evento
                        indiceSobrepasa = valoresdiferenciales.FindIndex(v => v > UmbralInferior);           // Encuentra el punto exacto en el que se sobrepasa el umbral. Mas lento.
                    }
                    double valordiferencial = valoresdiferenciales[indiceSobrepasa];


                    //// Timestamp del evento
                    //IntPtr p_primero;
                    //IntPtr p_datos;
                    //long p_inc;
                    //p_primero = buffer.first(ad7606.channels[^1]);
                    //p_inc = buffer.step();

                    //p_datos = IntPtr.Add(p_primero, (int)(p_inc * indiceSobrepasa));
                    //double timestamp =  Marshal.ReadInt64(p_datos);
                    //nanos_evento = timestamp;                     // Timestamp de esa medida (punto inicial del buffer)
                    configuracion.nanos_evento = Cola_Medidas[0][indiceSobrepasa];
                    SehaSobrepasadoUmbral = true;

                    Actualizar_consola("", false);
                    Actualizar_consola("+++++ DETECTADO EVENTO POR SOBREPASAR EL VALOR INSTANTANEO", true);
                    Escribir_Log?.Invoke("Info", "+++++ DETECTADO EVENTO POR SOBREPASAR EL VALOR INSTANTANEO");
                    cadena = string.Format("\t\tCANAL DIFERENCIAL QUE OCASIONA EL EVENTO = ({0}-{1})", ParDiferencial[0], ParDiferencial[1]);
                    Actualizar_consola(cadena, false);
                    Escribir_Log?.Invoke("Info", cadena);
                    cadena = string.Format("\t\tValor medido en el canal diferencial = {0,0:0.000}", CalcularValorCanal(ParDiferencial[0], valordiferencial));

                    if (configuracion.CanalesIntensidad.Contains(ParDiferencial[0]))
                    {
                        // Es un canal de intensidad.
                        cadena += " A.";
                    }
                    else
                    {
                        cadena += " V.";
                    }
                    Actualizar_consola(cadena, false);
                    Escribir_Log?.Invoke("Info", cadena);
                    cadena = "\t\tValores INSTANTANEOS de los canales en el momento del evento: ";

                    foreach (int canal in configuracion.Canales)
                    {
                        cadena += string.Format("CH {0} = {1,7:0.000}  | ", canal, CalcularValorCanal(canal, Cola_Medidas[canal][indiceSobrepasa]));
                    }
                    Actualizar_consola(cadena, false);
                    Escribir_Log?.Invoke("Info", cadena);
                    break;
                }
                if (SehaSobrepasadoUmbral)
                {
                    // Si surge un evento, no recorrer más los canales diferenciales. Si se quiere mensaje para cada par que puede ocasionar
                    // un evento debe desaparecer este bloque, asi mostraría mensaje para cada par diferencial
                    break;
                }
            }

            // Trato los canales que son individuales, si los hay, si todavia no se han sobrepasado los umbrales
            if (!SehaSobrepasadoUmbral)
            {
                foreach (int canal in configuracion.Canales)
                {
                    // Miro si hay algun canal que no este dentro de los pares diferenciales
                    bool tratarcanalindividual = true;
                    foreach (int[] ParDiferencial in configuracion.CanalesDiferenciales)
                    {
                        // Canales diferenciales
                        if (ParDiferencial.Contains(canal))
                        {
                            // EL canal está en algún par diferencial
                            tratarcanalindividual = false;
                            break;
                        }
                    }
                    if (tratarcanalindividual)
                    {
                        // Este canal es individual y no está en ningún par diferencial
                        UmbralSuperior = CalcularTensionUmbral(canal, configuracion.UmbralesEventos[canal - 1]);
                        UmbralInferior = CalcularTensionUmbral(canal, (-1) * configuracion.UmbralesEventos[canal - 1]);
                        max = Cola_Medidas[canal].Max();
                        min = Cola_Medidas[canal].Min();
                        if ((max > UmbralSuperior) || (min < UmbralInferior))
                        {
                            // En el canal analizado y la medida analizada hay algún valor que sobrepasa su umbral de valor instantaneo
                            int indiceSobrepasa;
                            if (max > UmbralSuperior)
                            {
                                //indiceSobrepasa = Cola_Medidas[canal].IndexOf(max);                                 // Encuentra el máximo. Rapido pero poco preciso el punto del evento
                                indiceSobrepasa = Cola_Medidas[canal].FindIndex(v => v > UmbralSuperior);           // Encuentra el punto exacto en el que se sobrepasa el umbral. Mas lento.
                            }
                            else
                            {
                                //indiceSobrepasa = Cola_Medidas[canal].IndexOf(min);                                 // Encuentra el máximo. Rapido pero poco preciso el punto del evento
                                indiceSobrepasa = Cola_Medidas[canal].FindIndex(v => v > UmbralInferior);           // Encuentra el punto exacto en el que se sobrepasa el umbral. Mas lento.
                            }
                            double valorSobrepasa = Cola_Medidas[canal][indiceSobrepasa];

                            // Timestamp del evento
                            configuracion.nanos_evento = Cola_Medidas[0][indiceSobrepasa];
                            SehaSobrepasadoUmbral = true;

                            Actualizar_consola("", false);
                            Actualizar_consola("+++++ DETECTADO EVENTO POR SOBREPASAR EL VALOR INSTANTANEO", true);
                            Escribir_Log?.Invoke("Info", "+++++ DETECTADO EVENTO POR SOBREPASAR EL VALOR INSTANTANEO");
                            cadena = string.Format("\t\tCANAL QUE OCASIONA EL EVENTO = CH{0}", canal);
                            Actualizar_consola(cadena, false);
                            Escribir_Log?.Invoke("Info", cadena);
                            cadena = string.Format("\t\tValor medido en el canal = {0,0:0.000}", CalcularValorCanal(canal, valorSobrepasa));
                           
                            if (configuracion.CanalesIntensidad.Contains(canal))
                            {
                                // Es un canal de intensidad.
                                cadena += " A.";
                            }
                            else
                            {
                                cadena += " V.";
                            }
                            Actualizar_consola(cadena, false);
                            Escribir_Log?.Invoke("Info", cadena);
                            cadena = "\t\tValores INSTANTANEOS de los canales en el momento del evento: ";

                            foreach (int ch in configuracion.Canales)
                            {
                                cadena += string.Format("CH {0} = {1,7:0.000}  | ", ch, CalcularValorCanal(ch, Cola_Medidas[ch][indiceSobrepasa]));
                            }
                            Actualizar_consola(cadena,  false);
                            Escribir_Log?.Invoke("Info", cadena);
                            break;
                        }
                    }
                    if (SehaSobrepasadoUmbral)
                    {
                        // Si surge un evento, no recorrer más los canales diferenciales. Si se quiere mensaje para cada par que puede ocasionar
                        // un evento debe desaparecer este bloque, asi mostraría mensaje para cada par diferencial
                        break;
                    }
                }
            }
            return SehaSobrepasadoUmbral;
        }





        private bool HaCesadoEvento()
        {
            // Comprueba que las señales no estan en evento porque no sobrepasan los umbrales
            // Se utiliza cuando se usa una señal de trigger. Asi, acaba de grabar cuando cesa el evento
            // Se mira que cese el evento desde el momento d eproducirse (nanos_evento)
            bool HayEvento = false;
            double UmbralSuperior;
            double UmbralInferior;
            double max;
            double min;
            List<double> valoresdiferenciales = new List<double>();
            IntPtr p_primero;
            double timestamp;

            // Leo los nanosegundos con los que comienza el buffer. Ultima medida
            p_primero = buffer.first(ad7606.channels[^1]);
            timestamp = Marshal.ReadInt64(p_primero);

            int indiceComienzoUltimaMedida = Cola_Medidas[0].IndexOf(timestamp);                    // A partir de aqui serán datos de la ultima medida, donde mirare si se sigue en evento

            // Se empiezan tratando los pares diferenciales
            foreach (int[] ParDiferencial in configuracion.CanalesDiferenciales)
            {
                UmbralSuperior = CalcularTensionUmbral(ParDiferencial[0], configuracion.UmbralesEventos[ParDiferencial[0] - 1]);
                UmbralInferior = CalcularTensionUmbral(ParDiferencial[0], (-1) * configuracion.UmbralesEventos[ParDiferencial[0] - 1]);

                // En vez de recorrer los valores para calcular los valores diferencias, hago resta de los valores en las listas de los canales
                valoresdiferenciales = Cola_Medidas[ParDiferencial[0]].Zip(Cola_Medidas[ParDiferencial[1]], (a, b) => a - b).ToList();          // Se restan los valores de ambas listas

                max = valoresdiferenciales.Skip(indiceComienzoUltimaMedida + 1).Max();               // Me salto los datos pre-evento
                min = valoresdiferenciales.Skip(indiceComienzoUltimaMedida + 1).Min();               // Me salto los datos pre-evento

                if ((max > UmbralSuperior) || (min < UmbralInferior))
                {
                    // El par diferencial de la medida analizada sobrepasa su umbral de valor instantaneo
                    HayEvento = true;
                    break;
                }
                if (!HayEvento)
                {
                    // Si surge un evento, no recorrer más los canales diferenciales. Si se quiere mensaje para cada par que puede ocasionar
                    // un evento debe desaparecer este bloque, asi mostraría mensaje para cada par diferencial
                    break;
                }
            }

            // Trato los canales que son individuales, si los hay, si todavia no se han sobrepasado los umbrales
            if (!HayEvento)
            {
                foreach (int canal in configuracion.Canales)
                {
                    // Miro si hay algun canal que no este dentro de los pares diferenciales
                    bool tratarcanalindividual = true;
                    foreach (int[] ParDiferencial in configuracion.CanalesDiferenciales)
                    {
                        // Canales diferenciales
                        if (ParDiferencial.Contains(canal))
                        {
                            // EL canal está en algún par diferencial
                            tratarcanalindividual = false;
                            break;
                        }
                    }
                    if (tratarcanalindividual)
                    {
                        // Este canal es individual y no está en ningún par diferencial
                        UmbralSuperior = CalcularTensionUmbral(canal, configuracion.UmbralesEventos[canal - 1]);
                        UmbralInferior = CalcularTensionUmbral(canal, (-1) * configuracion.UmbralesEventos[canal - 1]);
                        max = Cola_Medidas[canal].Skip(indiceComienzoUltimaMedida + 1).Max();             // Me salto los datos pre-evento
                        min = Cola_Medidas[canal].Skip(indiceComienzoUltimaMedida + 1).Min();             // Me salto los datos pre-evento
                        if ((max > UmbralSuperior) || (min < UmbralInferior))
                        {
                            // El canal analizado y la medida analizada sobrepasa su umbral de valor instantaneo
                            HayEvento = true;
                            break;
                        }
                    }
                    if (HayEvento)
                    {
                        // Si surge un evento, no recorrer más los canales diferenciales. Si se quiere mensaje para cada par que puede ocasionar
                        // un evento debe desaparecer este bloque, asi mostraría mensaje para cada par diferencial
                        break;
                    }
                }
            }
            return !HayEvento;
        }





        private async void Exportar_Evento_NPZ() 
        {
            // Función que una vez finalizada la medida de un evento(Pre y post) y con los datos en la Cola, los traslada a un archivo de NumpyArray(NPZ).
            // Se toma esta decisión porque, ante el gran volumen de datos, la Raspberry tarda del orden de 1 minuto en crear los archivos TXT.
            // De la cola actual, se añade un elemento para almacenar la fecha del evento.


            String nombre_fichero_evento;
            string NombreParaArchivos = "";

            Escribir_Log?.Invoke("Debug", "\t\tSe inicia el modulo Exportar_Evento_NPZ");
            // Dado que la captura se realiza en sergundo plano, se actualizan los controles mediante Invoke
            Dispatcher.UIThread.Invoke(new Action(() => { NombreParaArchivos = TextBox_NombreParaArchivos.Text; }));

            // Se comienza la creación del archivo de estados
            if (Estado == "CONTINUO")
            {
                // Medida continua
                nombre_fichero_evento = configuracion.ruta_capturas + Path.DirectorySeparatorChar + "CONTINUO-" + NombreParaArchivos + '_' + DateTime.Now.ToString("dd'_'MM'_'yyyy'_'HH'_'mm'_'ss") + ".npz";
            }
            else
            {
                // Medida de un evento
                nombre_fichero_evento = configuracion.ruta_capturas + Path.DirectorySeparatorChar + "EVENTO-" + NombreParaArchivos + '_' + DateTime.Now.ToString("dd'_'MM'_'yyyy'_'HH'_'mm'_'ss") + ".npz";
            }
            Escribir_Log?.Invoke("Info", $"\t\tSe guardará el EVENTO en el archivo: {nombre_fichero_evento}");
            UltimoEvento = nombre_fichero_evento;
            Dispatcher.UIThread.Invoke(new Action(() => { BtnVerUltimo.IsVisible = true; }));
            //this.Dispatcher.Invoke(new Action(() => { BtnAbrirEventos.IsVisible = true; }));

            var dict = new Dictionary<string, Array>();
            string nombre;

            if (Estado == "CONTINUO")
            {
                // Medida continua
                for (int i = 0; i < 9; i++)
                {
                    nombre = "arr_" + i + ".npy";
                    dict.Add(nombre, Cola_Medidas_Continua[i].ToArray());
                }
            }
            else
            {
                // Eventos
                for (int i = 0; i < 9; i++)
                {
                    nombre = "arr_" + i + ".npy";
                    dict.Add(nombre, Cola_Medidas[i].ToArray());
                }
            }

            // Salvar la configuracion
            configuracion.Fecha_evento = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss");
            string cadena_configuracion = configuracion.ExportarValores_cadena();
            byte[] bytes = System.Text.Encoding.UTF8.GetBytes(cadena_configuracion);
            dict.Add("configuracion.npy", bytes);

            try
            {
                np.Save_Npz(dict, nombre_fichero_evento);
                //Actualizar_consola("\t\tArchivo de evento creado: " + nombre_fichero_evento, false);
                Actualizar_consola("\t\tArchivo de evento creado: " + System.IO.Path.GetFileName(nombre_fichero_evento), false);
            }
            catch (Exception ex)
            {
                await MessageBoxManager.GetMessageBoxStandard("Error", "ERROR EN LA CREACIÓN DEL ARCHIVO DEL EVENTO O DE INFORMACIÓN.Excepción: " + ex.ToString(), ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowWindowDialogAsync(TopLevel.GetTopLevel(this) as Window);
                Actualizar_consola("\t\t********** ERROR EN LA CREACIÓN DEL ARCHIVO DEL EVENTO", true);
                Escribir_Log?.Invoke("Info", "\t\t********** ERROR EN LA CREACIÓN DEL ARCHIVO DEL EVENTO");
                return;
            }
        }




        List<double> Leer_Medidas_Desde_Buffer(int indice)
        {
            // Desde el Buffer, trae a una lista de double los datos de un canal (1-8) o timestamp (0)
            // Devuelve las medidas en los milivoltios medidos por el AD7606. Esos milivoltios despues se traducen en un determinado valor de la variable medida
            List <double>medida = new List<double>();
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
                    for (i = 0; i < Tamanobuffer ; i++)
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





        private void Tratar_estado_canales()
        {
            /// Esta funcion será llamada en una medida EVENTOS para comprobar si ha cambiado el estado de valores en los canales. Será llamada cada 2 segundos.
            /// Dependiendo de las configuraciones de la medida puede que se trate de calcular el RMS o valores continuos.
            /// Se comprueba que a veces el estado se queda en las transiciones, por ejemplo en 0,2V cuando está bajando a 0, como despues la variacón es menor
            /// del umbral, no vuelve a actualizar.
            /// En lugar de comprobar la última medida, comprobará la medida X milisegundos antes de la última.Se presupone que la señal cambia su estado
            /// antes de medio segundo. Una vez detectada variación X milisegundos antes, el estado tomará el de la última medida. Soy conocedor de que podría caerse
            /// en problemas similares a lo anterior(v2) si la señal cambia justo en esos últimos X milisegundos. No obstante los errores serán mucho menores.
            /// SOLO CON QUE HAYA CAMBIOS EN UN CANAL TRATARÉ EL CAMBIO DE ESTADO.
            /// POR LIMPIEZA DEL PROCESO, SOLO ACTUALIZO EL ESTADO DE LOS CANALES SI NO ESTÁ DURANTE UN EVENTO. Para evitar ruido en los mensajes.

            int Muestraanterior;
            bool HayCambios;
            double valordiferencial;
            double valordiferencialultimo;
            bool tratarcanalindividual;
            double valor;
            double valorultimo;
            string texto_consola;
            string texto_archivo;

            if (Estado == "MIDIENDO")
            {
                Muestraanterior = Cola_Medidas[0].Count- (int)(((double)TIEMPO_ANTERIOR_EN_MSEG_MIRAR_VARIACION / 1000) * Tamanobuffer / configuracion.SegundosBuffer);
                HayCambios = false;

                if (Muestraanterior > 0)
                {
                    //Compruebo que hay variacion en los canales con la medida de hace X milisegundos y que tambien el cambio es real en la última medida
                    foreach (int[] ParDiferencial in configuracion.CanalesDiferenciales)
                    {
                        if (configuracion.CalcularRMS[ParDiferencial[0] - 1])
                        {
                            // Se calcula el RMS. Se calcula el RMS de los ultmos valores de datos
                            valordiferencial = Calcular_rms_ultimos_valores_cola(Cola_Medidas, Muestraanterior, ParDiferencial[0], ParDiferencial[1]);
                            valordiferencialultimo = Calcular_rms_ultimos_valores_cola(Cola_Medidas, Cola_Medidas[0].Count - 1, ParDiferencial[0], ParDiferencial[1]);
                        }
                        else
                        {
                            // No se calcula el RMS.
                            valordiferencial = Cola_Medidas[ParDiferencial[0]][Muestraanterior] - Cola_Medidas[ParDiferencial[1]][Muestraanterior];
                            valordiferencial = CalcularValorCanal(ParDiferencial[0], valordiferencial);
                            valordiferencialultimo = Cola_Medidas[ParDiferencial[0]][Cola_Medidas[0].Count - 1] - Cola_Medidas[ParDiferencial[1]][Cola_Medidas[0].Count - 1];
                            valordiferencialultimo = CalcularValorCanal(ParDiferencial[0], valordiferencialultimo);
                        }
                        if (ValoresCanales[ParDiferencial[0] - 1] == null)
                        {
                            // Es la primera vez y tengo que ver sí o sí si hay tensión
                            HayCambios = true;
                            break;               // Dejo de recorrer los pares diferenciales
                        }
                        else if ((Math.Abs((double)(valordiferencial - ValoresCanales[ParDiferencial[0] - 1])) > configuracion.ValoresConsiderarVariacion[ParDiferencial[0] - 1]) &&  
                                (Math.Abs((double)(valordiferencialultimo - ValoresCanales[ParDiferencial[0] - 1])) > configuracion.ValoresConsiderarVariacion[ParDiferencial[0] - 1]))
                        {
                            // La tensión del canal ha variado más del valor configurado
                            HayCambios = true;
                            break;               // Dejo de recorrer los pares diferenciales 
                        }
                    }


                    if (!HayCambios)
                    {
                        // REcorro los canales si no se han producido todavía cambios
                        foreach (int canal in configuracion.Canales)
                        {
                            // Miro si hay algun canal que no este dentro de los diferenciales y haya que recoger sus datos
                            tratarcanalindividual = true;
                            foreach (int[] ParDiferencial in configuracion.CanalesDiferenciales)
                            {
                                // Canales diferenciales
                                if (ParDiferencial.Contains(canal))
                                {
                                    // EL canal está en algún par diferencial
                                    tratarcanalindividual = false;
                                    break;
                                }
                            }
                            if (tratarcanalindividual)
                            {
                                if (configuracion.CalcularRMS[canal - 1])
                                {
                                    // Se calcula el RMS. Se calcula el RMS de los ultmos valores de datos
                                    valor = Calcular_rms_ultimos_valores_cola(Cola_Medidas, Muestraanterior, canal, null);
                                    valorultimo = Calcular_rms_ultimos_valores_cola(Cola_Medidas, Cola_Medidas[0].Count - 1, canal, null);
                                }
                                else
                                {
                                    valor = Cola_Medidas[canal][Muestraanterior];
                                    valor = CalcularValorCanal(canal, valor);
                                    valorultimo = Cola_Medidas[canal][Cola_Medidas[0].Count - 1];
                                    valorultimo = CalcularValorCanal(canal, valorultimo);
                                }
                                if (ValoresCanales[canal - 1] == null)
                                {
                                    // Es la primera vez y tengo que ver sí o sí si hay tensión
                                    HayCambios = true;
                                    break;               // Dejo de recorrer los canales
                                }
                                                     
                                else if ((Math.Abs((double)(valor - ValoresCanales[canal - 1])) > configuracion.ValoresConsiderarVariacion[canal - 1]) &&
                                        (Math.Abs((double)(valorultimo - ValoresCanales[canal - 1])) > configuracion.ValoresConsiderarVariacion[canal - 1]))
                                {
                                    // La tensión del canal ha variado más del coeficiente configurado
                                    HayCambios = true;
                                    break;               // Dejo de recorrer los canales 
                                }


                            }
                        }
                    }

                    // Si hay cambios, actualizo el estado de los canales con el valor de la ÚLTIMA medida
                    if (HayCambios)
                    {
                        HayCambios = false;
                        foreach (int[] ParDiferencial in configuracion.CanalesDiferenciales)
                        {
                            if (configuracion.CalcularRMS[ParDiferencial[0] - 1])
                            {
                                // Se calcula el RMS. Se calcula el RMS de los ultmos valores de datos
                                valordiferencial = Calcular_rms_ultimos_valores_cola(Cola_Medidas, Cola_Medidas[0].Count - 1, ParDiferencial[0], ParDiferencial[1]);
                            }
                            else
                            {
                                // No se calcula el RMS.
                                valordiferencial = Cola_Medidas[ParDiferencial[0]][Cola_Medidas[0].Count - 1] - Cola_Medidas[ParDiferencial[1]][Cola_Medidas[0].Count - 1];
                                valordiferencial = CalcularValorCanal(ParDiferencial[0], valordiferencial);
                            }
                            ValoresCanales[ParDiferencial[0] - 1] = valordiferencial;
                                    }
                        foreach (int canal in configuracion.Canales)
                        {
                            // Miro si hay algun canal que no este dentro de los diferenciales
                            tratarcanalindividual = true;
                            foreach (int[] ParDiferencial in configuracion.CanalesDiferenciales)
                            {
                                // Canales diferenciales
                                if (ParDiferencial.Contains(canal))
                                {
                                    // EL canal está en algún par diferencial
                                    tratarcanalindividual = false;
                                    break;
                                }
                            }
                            if (tratarcanalindividual)
                            {
                                if (configuracion.CalcularRMS[canal - 1])
                                {
                                    // Se calcula el RMS. Se calcula el RMS de los ultimos valores de datos
                                    valor = Calcular_rms_ultimos_valores_cola(Cola_Medidas, Cola_Medidas[0].Count - 1, canal, null);
                                }
                                else
                                {
                                    valor = Cola_Medidas[canal][Cola_Medidas[0].Count - 1];
                                    valor = CalcularValorCanal(canal, valor);
                                }
                                ValoresCanales[canal - 1] = valor;
                            }
                        }
                        // Ya he actualizado valores de los estados de los canales. Paso los valores a pantalla y archivo
                        try
                        {
                            StreamWriter sw = System.IO.File.AppendText(nombre_fichero_estados);

                            // Se ha abierto el archivo. Lo proceso
                            texto_archivo = DateTime.Now.ToString("dd/MM/yyyy-HH:mm:ss").PadRight(25);                                      // Columna de la Fecha
                            texto_consola = "";

                            // Cadena para el archivo
                            foreach (int canal in configuracion.Canales)
                            {
                                if (ValoresCanales[canal - 1] != null)
                                {
                                    texto_archivo += (string.Format("{0,0:0.00}", ValoresCanales[canal - 1]).Replace('.', ',')).PadLeft(15);    // Columnas de valores de canales
                                }

                            }
                            // Texto para la pantalla y log
                            foreach (int[] ParDiferencial in configuracion.CanalesDiferenciales)
                            {
                                // Canales diferenciales
                                texto_consola += ("CH(" + ParDiferencial[0].ToString() + "-" + ParDiferencial[1].ToString() + ")= " + string.Format("{0,0:0.00}", ValoresCanales[ParDiferencial[0] - 1])).Replace('.', ',').PadLeft(15);

                                if (configuracion.CanalesIntensidad.Contains(ParDiferencial[0]))
                                {
                                    // Es un canal de intensidad.
                                    texto_consola += " A.";
                                }
                                else
                                {
                                    texto_consola += " V.";
                                }
                            }



                            foreach (int canal in configuracion.Canales)
                            {
                                // Miro si hay algun canal que no este dentro de los diferenciales y haya que recoger sus datos
                                tratarcanalindividual = true;
                                foreach (int[] ParDiferencial in configuracion.CanalesDiferenciales)
                                {
                                    // Canales diferenciales
                                    if (ParDiferencial.Contains(canal))
                                    {
                                        // EL canal está en algún par diferencia
                                        tratarcanalindividual = false;
                                        break;
                                    }
                                }
                                if (tratarcanalindividual)
                                {
                                    texto_consola += ("CH" + canal.ToString() + "= " + string.Format("{0,0:0.00}", ValoresCanales[canal - 1]).Replace('.', ',')).PadLeft(15);
                                    if (configuracion.CanalesIntensidad.Contains(canal))
                                    {
                                        // Es un canal de intensidad.
                                        texto_consola += " A.";
                                    }
                                    else
                                    {
                                        texto_consola += " V.";
                                    }
                                }
                            }
                            Actualizar_consola("Detectado cambio en el estado de los canales: " + texto_consola, true);
                            Escribir_Log?.Invoke("Info", "Detectado cambio en el estado de los canales: " + texto_consola);
                            sw.WriteLine(texto_archivo + "\n");
                            sw.Close();
                        }
                        catch (FileNotFoundException)
                        {
                            Actualizar_consola("*** ERROR EN LA APERTURA DEL ARCHIVO DE ESTADOS DE LOS CANALES", false);
                            Escribir_Log?.Invoke("Info", "*** ERROR EN LA APERTURA DEL ARCHIVO DE ESTADOS DE LOS CANALES");
                        }
                    }
                }
            }
        }




        private void Tratar_estado_canales_medida_continua()
        {
            /// Trata el estado de los canales en una medida continua, para mostrar valores en consola y grabar datos al archivo
            /// Esta funcion será llamada en una medida CONTINUA para comprobar si ha cambiado el estado de valores en los canales.
            /// Dependiendo de las configuraciones de la medida puede que se trate de calcular el RMS o valores continuos.
            /// Graba valores periodicos en el archivo por lo que por coherencia se debería aplicar para configuracion de calculo RMS o valores casi estables.
            /// Muestra en pantalla solo si hay variaciones. Haya variaciones o no, guarda el valor para las gráficas.
            /// Si se captura cada p.e. cada 500 mseg. un pico d eduracion inferior no lo capturará.
            /// Se comprueba que a veces el estado se queda en las transiciones, por ejemplo en 0,2V cuando está bajando a 0, como despues la variacón es menor
            /// del umbral, no vuelve a actualizar.
            /// Comprobará la medida X milisegundos antes de la última.Se presupone que la señal cambia su estado
            /// antes de medio segundo. Una vez detectada variación X milisegundos antes, el estado tomará el de la última medida. Soy conocedor de que podría caerse
            /// en problemas similares a lo anterior(v2) si la señal cambia justo en esos últimos X milisegundos. No obstante los errores serán mucho menores.

            /// SOLO CON QUE HAYA CAMBIOS EN UN CANAL TRATARÉ EL CAMBIO DE ESTADO.

            int Muestraanterior;
            bool HayCambios;
            double valordiferencial;
            double valordiferencialultimo;
            bool tratarcanalindividual;
            double valor;
            double valorultimo;
            string texto_consola;
            string texto_archivo;

            if (Cola_Medidas.Count == 0)
            {
                // Cola sin datos (primera vez). Se prepara la lista para las listas de timestamp y canales 
                Resetear_Cola();
            }
            else
            {
                // En medidas continuas la Cola estará vacia, asi que la vacio de los datos anteriores
                Cola_Medidas[0].Clear();

                // Traigo los datos de los canales
                foreach (int canal in configuracion.Canales)
                {
                    Cola_Medidas[canal].Clear();
                }
            }

            if (Cola_Medidas_Continua.Count == 0)
            {
                // Cola sin datos (primera vez). Se prepara la lista para las listas de timestamp y canales 
                Resetear_Cola_Medidas_Continua();
            }



            // Ahora traigo los datos desde el buffer de medidas
            // Traigo los datos del Timestamp
            Cola_Medidas[0] = Cola_Medidas[0].Concat(Leer_Medidas_Desde_Buffer(0)).ToList();
  
                    
            // Traigo los datos de los canales
            foreach (int canal in configuracion.Canales)
            {
                Cola_Medidas[canal] = Cola_Medidas[canal].Concat(Leer_Medidas_Desde_Buffer(canal)).ToList();
            }

            Muestraanterior = Cola_Medidas[0].Count - (int)(((double)TIEMPO_ANTERIOR_EN_MSEG_MIRAR_VARIACION / 1000) * Tamanobuffer / configuracion.SegundosBuffer);
            HayCambios = false;

            if (Muestraanterior > 0)
            {
                //Compruebo que hay variacion en los canales con la medida de hace X milisegundos y que tambien el cambio es real en la última medida
                foreach (int[] ParDiferencial in configuracion.CanalesDiferenciales)
                {
                    if (configuracion.CalcularRMS[ParDiferencial[0] - 1])
                    {
                        // Se calcula el RMS. Se calcula el RMS de los ultmos valores de Cola_Medidas
                        valordiferencial = Calcular_rms_ultimos_valores_cola(Cola_Medidas, Muestraanterior, ParDiferencial[0], ParDiferencial[1]);
                        valordiferencialultimo = Calcular_rms_ultimos_valores_cola(Cola_Medidas, Cola_Medidas[0].Count - 1, ParDiferencial[0], ParDiferencial[1]);
                    }
                    else
                    {
                        // No se calcula el RMS.
                        valordiferencial = Cola_Medidas[ParDiferencial[0]][Muestraanterior] - Cola_Medidas[ParDiferencial[1]][Muestraanterior];
                        valordiferencial = CalcularValorCanal(ParDiferencial[0], valordiferencial);
                        valordiferencialultimo = Cola_Medidas[ParDiferencial[0]][Cola_Medidas[0].Count - 1] - Cola_Medidas[ParDiferencial[1]][Cola_Medidas[0].Count - 1];
                        valordiferencialultimo = CalcularValorCanal(ParDiferencial[0], valordiferencialultimo);
                    }
                    if (ValoresCanales[ParDiferencial[0] - 1] == null)
                    {
                        // Es la primera vez y tengo que ver sí o sí si hay tensión
                        HayCambios = true;
                        break;               // Dejo de recorrer los pares diferenciales
                    }
                    else if ((Math.Abs((double)(valordiferencial - ValoresCanales[ParDiferencial[0] - 1])) > configuracion.ValoresConsiderarVariacion[ParDiferencial[0] - 1]) &&
                            (Math.Abs((double)(valordiferencialultimo - ValoresCanales[ParDiferencial[0] - 1])) > configuracion.ValoresConsiderarVariacion[ParDiferencial[0] - 1]))
                    {
                        // La tensión del canal ha variado más del valor configurado
                        HayCambios = true;
                        break;               // Dejo de recorrer los pares diferenciales 
                    }
                }


                if (!HayCambios)
                {
                    // REcorro los canales si no se han producido todavía cambios
                    foreach (int canal in configuracion.Canales)
                    {
                        // Miro si hay algun canal que no este dentro de los diferenciales y haya que recoger sus datos
                        tratarcanalindividual = true;
                        foreach (int[] ParDiferencial in configuracion.CanalesDiferenciales)
                        {
                            // Canales diferenciales
                            if (ParDiferencial.Contains(canal))
                            {
                                // EL canal está en algún par diferencial
                                tratarcanalindividual = false;
                                break;
                            }
                        }
                        if (tratarcanalindividual)
                        {
                            if (configuracion.CalcularRMS[canal - 1])
                            {
                                // Se calcula el RMS. Se calcula el RMS de los ultmos valores de datos
                                valor = Calcular_rms_ultimos_valores_cola(Cola_Medidas, Muestraanterior, canal, null);
                                valorultimo = Calcular_rms_ultimos_valores_cola(Cola_Medidas, Cola_Medidas[0].Count - 1, canal, null);
                            }
                            else
                            {
                                valor = Cola_Medidas[canal][Muestraanterior];
                                valor = CalcularValorCanal(canal, valor);
                                valorultimo = Cola_Medidas[canal][Cola_Medidas[0].Count - 1];
                                valorultimo = CalcularValorCanal(canal, valorultimo);
                            }
                            if (ValoresCanales[canal - 1] == null)
                            {
                                // Es la primera vez y tengo que ver sí o sí si hay tensión
                                HayCambios = true;
                                break;               // Dejo de recorrer los canales
                            }

                            else if ((Math.Abs((double)(valor - ValoresCanales[canal - 1])) > configuracion.ValoresConsiderarVariacion[canal - 1]) &&
                                    (Math.Abs((double)(valorultimo - ValoresCanales[canal - 1])) > configuracion.ValoresConsiderarVariacion[canal - 1]))
                            {
                                // La tensión del canal ha variado más del coeficiente configurado
                                HayCambios = true;
                                break;               // Dejo de recorrer los canales 
                            }


                        }
                    }
                }
                // Acaba la comprobacion de si hay cambios



                // Al contrario de la captura por eventos, aqui siempre compruebo los valores para dejarlos en Cola que se guardará
                // Los valores los añado a la Cola de medidas continuas
                // Si hay cambios, actualizo el estado de los canales con el valor de la ÚLTIMA medida
                Cola_Medidas_Continua[0].Add(Cola_Medidas[0][Cola_Medidas[0].Count - 1]);
                foreach (int[] ParDiferencial in configuracion.CanalesDiferenciales)
                {
                    if (configuracion.CalcularRMS[ParDiferencial[0] - 1])
                    {
                        // Se calcula el RMS. Se calcula el RMS de los ultmos valores de datos
                        valordiferencial = Calcular_rms_ultimos_valores_cola(Cola_Medidas, Cola_Medidas[0].Count - 1, ParDiferencial[0], ParDiferencial[1]);
                    }
                    else
                    {
                        // No se calcula el RMS.
                        valordiferencial = Cola_Medidas[ParDiferencial[0]][Cola_Medidas[0].Count - 1] - Cola_Medidas[ParDiferencial[1]][Cola_Medidas[0].Count - 1];
                        valordiferencial = CalcularValorCanal(ParDiferencial[0], valordiferencial);
                    }
                    if (HayCambios) ValoresCanales[ParDiferencial[0] - 1] = valordiferencial;
                    //Cola_Medidas_Continua[ParDiferencial[0]].Add(valordiferencial);
                    //Cola_Medidas_Continua[ParDiferencial[1]].Add(0);
                    Cola_Medidas_Continua[ParDiferencial[0]].Add(CalcularValorSalidaAD7606(ParDiferencial[0], valordiferencial));
                    Cola_Medidas_Continua[ParDiferencial[1]].Add(0);

                }
                foreach (int canal in configuracion.Canales)
                {
                    // Miro si hay algun canal que no este dentro de los diferenciales
                    tratarcanalindividual = true;
                    foreach (int[] ParDiferencial in configuracion.CanalesDiferenciales)
                    {
                        // Canales diferenciales
                        if (ParDiferencial.Contains(canal))
                        {
                            // EL canal está en algún par diferencial
                            tratarcanalindividual = false;
                            break;
                        }
                    }
                    if (tratarcanalindividual)
                    {
                        if (configuracion.CalcularRMS[canal - 1])
                        {
                            // Se calcula el RMS. Se calcula el RMS de los ultimos valores de datos
                            valor = Calcular_rms_ultimos_valores_cola(Cola_Medidas, Cola_Medidas[0].Count - 1, canal, null);
                        }
                        else
                        {
                            valor = Cola_Medidas[canal][Cola_Medidas[0].Count - 1];
                            valor = CalcularValorCanal(canal, valor);
                        }
                        if (HayCambios) ValoresCanales[canal - 1] = valor;
                        Cola_Medidas_Continua[canal].Add(CalcularValorSalidaAD7606(canal, valor));
                    }
                }

                if (HayCambios)
                {
                    // Ya he actualizado valores de los estados de los canales. Paso los valores a pantalla y archivo
                    try
                    {
                        StreamWriter sw = System.IO.File.AppendText(nombre_fichero_estados);

                        // Se ha abierto el archivo. Lo proceso
                        texto_archivo = DateTime.Now.ToString("dd/MM/yyyy-HH:mm:ss").PadLeft(25);                                      // Columna de la Fecha
                        texto_consola = DateTime.Now.ToString("dd/MM/yyyy-HH:mm:ss").PadLeft(25);

                        // Cadena para el archivo
                        foreach (int canal in configuracion.Canales)
                        {
                            if (ValoresCanales[canal - 1] != null)
                            {
                                texto_archivo += (string.Format("{0,0:0.00}", ValoresCanales[canal - 1]).Replace('.', ',')).PadLeft(15);    // Columnas de valores de canales
                            }

                        }
                        // Texto para la pantalla y log
                        foreach (int[] ParDiferencial in configuracion.CanalesDiferenciales)
                        {
                            // Canales diferenciales
                            texto_consola += ("CH(" + ParDiferencial[0].ToString() + "-" + ParDiferencial[1].ToString() + ")= " + string.Format("{0,0:0.00}", ValoresCanales[ParDiferencial[0] - 1])).Replace('.', ',').PadLeft(15);

                            if (configuracion.CanalesIntensidad.Contains(ParDiferencial[0]))
                            {
                                // Es un canal de intensidad.
                                texto_consola += " A.";
                            }
                            else
                            {
                                texto_consola += " V.";
                            }
                        }



                        foreach (int canal in configuracion.Canales)
                        {
                            // Miro si hay algun canal que no este dentro de los diferenciales y haya que recoger sus datos
                            tratarcanalindividual = true;
                            foreach (int[] ParDiferencial in configuracion.CanalesDiferenciales)
                            {
                                // Canales diferenciales
                                if (ParDiferencial.Contains(canal))
                                {
                                    // EL canal está en algún par diferencia
                                    tratarcanalindividual = false;
                                    break;
                                }
                            }
                            if (tratarcanalindividual)
                            {
                                texto_consola += ("CH" + canal.ToString() + "= " + string.Format("{0,0:0.00}", ValoresCanales[canal - 1]).Replace('.', ',')).PadLeft(15);
                                if (configuracion.CanalesIntensidad.Contains(canal))
                                {
                                    // Es un canal de intensidad.
                                    texto_consola += " A.";
                                }
                                else
                                {
                                    texto_consola += " V.";
                                }
                            }
                        }
                        Actualizar_consola("Detectado cambio en el estado de los canales: " + texto_consola, true);
                        Escribir_Log?.Invoke("Info", "Detectado cambio en el estado de los canales: " + texto_consola);
                        sw.WriteLine(texto_archivo + "\n");
                        sw.Close();
                    }
                    catch (FileNotFoundException)
                    {
                        Actualizar_consola("*** ERROR EN LA APERTURA DEL ARCHIVO DE ESTADOS DE LOS CANALES", false);
                        Escribir_Log?.Invoke("Info", "*** ERROR EN LA APERTURA DEL ARCHIVO DE ESTADOS DE LOS CANALES");
                    }
                }
            }
        }



        private void BtnEvento_Click(object sender, RoutedEventArgs e)
        {
            // Se fuerza la ocurrencia de un evento
            Estado = "EVENTO-FORZADO";
        }




        private void BtnLimpiarConsola_Click(object sender, RoutedEventArgs e)
        {
            // Limpio la consola de texto
            Consola.Text = "";
        }



        private void BtnAbrirEventos_Click(object sender, RoutedEventArgs e)
        {
            // Se abrirá ventana para ver las gráficas de los eventos
            VentanaVerGraficas WindowGraficos = new VentanaVerGraficas();
            WindowGraficos.Show();
        }




        private void BtnVerUltimo_Click(object sender, RoutedEventArgs e)
        {
            // Se abrirá ventana para ver eventos y se abrirá el último evento
            if (UltimoEvento != "")
            {
                VentanaVerGraficas WindowGraficos = new VentanaVerGraficas();
                WindowGraficos.Show();
                WindowGraficos.Abrir_Archivo_Desde_Fuera(UltimoEvento);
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
                //procesocapturador?.Dispose();
                _cts?.Dispose();
                _cts = null;
                procesocapturador = null;
            }
        }


        public async void BtnTEST_Click(object sender, RoutedEventArgs e)
        {
            // Funcion para el boton de test
            uint tamanodelbuffer = 2000;
            
            double SegundosBuffer = 1.0;

            bool HaHabidoErrores = true;

            IntPtr p_datos;
            long p_inc;
            long nsInicial;
            long nsFinal;
            


            if (ad7606 == null)
            {

                while (HaHabidoErrores)
                {
                    try
                    {
                        // Inicializar
                        BtnTEST.Content = "INICIANDO...";
                        Inicializar_TEST();


                        // Calibrar
                        BtnTEST.Content = "CALIBRANDO...";
                        buffer?.Dispose(); // Destruyo buffers anteriores de posibles pasadas anteriores.
                        buffer = new IOBuffer(ad7606, tamanodelbuffer);
                        buffer.refill();
                        // Calculo el numero de muestras del bufer para que contenga el numero de segundos seleccionado en la configuración
                        p_datos = buffer.first(ad7606.channels[^1]);
                        p_inc = buffer.step();
                        nsInicial = Marshal.ReadInt64(p_datos);
                        p_datos = IntPtr.Add(p_datos, (int)(p_inc * (tamanodelbuffer - 1)));
                        nsFinal = Marshal.ReadInt64(p_datos);
                        Tamanobuffer = (uint)(SegundosBuffer * 1000000000 * tamanodelbuffer / (nsFinal - nsInicial));
                        buffer?.Dispose();       // Se destruye para que coja el nuevo tamaño de muestra
                        await Task.Delay(100);
                        buffer = new IOBuffer(ad7606, Tamanobuffer);
                        HaHabidoErrores = false;
                    }
                    catch
                    {
                        HaHabidoErrores = true;
                    }
                }


                // Medir
                ContinuarCapturando = false;
                // Para no bloquear el programa por la demanda de la captura continua, se ejecutará la captura en segundo plano. 
                if (procesocapturador != null && !procesocapturador.IsCompleted)
                    return;
                _cts = new CancellationTokenSource();
                procesocapturador = Task.Run(() => Procesocapturador_TEST_DoWork(_cts.Token));

            }

            if (ContinuarCapturando)
            {
                // Parar
                ContinuarCapturando = false;
                //Proceso_parado = false;
                bool parado;

                while (!Proceso_parado)
                {
                    await Task.Delay(100);
                    lock (_lock)
                    {
                        parado = Proceso_parado;
                    }

                    if (parado)
                    {
                        break;
                    }



                }
                BtnTEST.Content = "CAPTURAR";

            }
            else
            {
                ContinuarCapturando = true;
                //Proceso_parado = false;
                await Task.Delay(100);
                BtnTEST.Content = "MIDIENDO...";
                //while (!Proceso_parado) { };

            }

        }


        async void Procesocapturador_TEST_DoWork(CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    //Leer_datos_TEST();
                    //await Task.Delay(100, token);  // ← SIEMPRE USAR AWAIT, NO Thread.Sleep

                    if (ContinuarCapturando)
                    {
                        // EJECUTAR SOLO SI NO ESTÁ EN PAUSA
                        Leer_datos_TEST();
                    }
                    else
                    {
                        // ESTÁ EN PAUSA - esperar sin consumir CPU
                        // Esperar pero poder salir por cancelación
                        await Task.Delay(100, token).ContinueWith(t => { Proceso_parado = true; });
                        continue;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Cancelación normal
            }
            catch (Exception ex)
            {
                var caca = TopLevel.GetTopLevel(this);
                await MessageBoxManager.GetMessageBoxStandard("Error", "Error: " + ex.Message, ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowWindowDialogAsync(TopLevel.GetTopLevel(this) as Window);
            }
        }


        private async void Leer_datos_TEST()
        {
            int MilisegundosEntreMedidas = 500; 
            DateTime hora_inicio;
            double tiempoProcesoMedida = 0;
            double tiempoParada = 0;

            hora_inicio = DateTime.Now;
            var comienzo_medida = Stopwatch.StartNew();
            IntPtr p_primero;
            double valor;


            while (ContinuarCapturando)
            {
                lock (_lock)
                {
                    Proceso_parado = false;
                }
                try
                {
                    comienzo_medida.Restart();
                    buffer.refill();

                    p_primero = buffer.first(ad7606.channels[^1]);
                    valor = Marshal.ReadInt64(p_primero);
                    Dispatcher.UIThread.Invoke(new Action(() => { BtnTEST.Content = $"... {valor}"; }));


                    tiempoProcesoMedida = comienzo_medida.Elapsed.TotalMilliseconds;
                    tiempoParada = MilisegundosEntreMedidas - tiempoProcesoMedida;

                    if (tiempoParada > 0)
                    {
                        Thread.Sleep((int)(tiempoParada));
                    }
                }
                catch (Exception ex)
                {
                    //continue;
                    buffer?.Dispose();       // Se destruye para que coja el nuevo tamaño de muestra
                    await Task.Delay(100);
                    buffer = new IOBuffer(ad7606, Tamanobuffer);
                }
            }
            lock (_lock)
            {
                Proceso_parado = true;
            }
            
        }


        private void Inicializar_TEST()
        {
            int Oversampling = 32;

            string valores_str; 
            
            ctx?.Dispose();
            ctx = new Context("ip:192.168.31.68");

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

            // El valor de Oversampling está entre los posibles
            ad7606.find_attribute("oversampling_ratio").write(Oversampling);


        }
    }
}
