#pragma warning disable CA1416
#pragma warning disable IDE0090
#pragma warning disable IDE0044
#pragma warning disable IDE0028

using iio;
using Microsoft.Win32;
using NumSharp.Utilities;
using ScottPlot;
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.IO.Ports;
using System.Linq;
using System.Net.NetworkInformation;
using System.Numerics;
using System.Reflection;
using System.Runtime.ConstrainedExecution;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Policy;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.Logging;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Markup;
//using System.Windows.Media;
//using System.Drawing;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Xml.Linq;
using static System.Net.Mime.MediaTypeNames;
//using System.Windows.Media;
//using System.Windows.Media.Imaging;
//using System.Windows.Navigation;
//using System.Windows.Shapes;
//using NumSharp;
//using iio;
using static System.Net.WebRequestMethods;
//using static System.Runtime.InteropServices.JavaScript.JSType;


namespace Captura_Eventos_AD7606
{
    /// <summary>
    /// Lógica de interacción para MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        // CONSTANTES
        const int NUM_INTENTOS = 2;                         // Numero de intentos de encontrar dispositivo


        // VARIABLES GLOBALES
        SolidColorBrush color_boton_activo;                 // Color de un boton pulsado. Para marcar la tarea que se está ejecutando
        SolidColorBrush color_texto_boton_activo;           // Color del texto de un boton pulsado. Para marcar la tarea que se está ejecutando
        public bool es_posible_salir_tarea;                 // Indica que se puede saslir de la tarea principal (p.e. no se está capturando)
        string tarea_ejecutandose;                          // Indica la tarea que se está ejecutando ("", "PseudoOsciloscopio", "Capturar", "Graficas")
        public List<string> Dispositivos = new List<string>();     // Dispositivos encontrados
        public AppLogger logger;                                    // Clase de creacion de el log de la aplicación


        public MainWindow()
        {
            InitializeComponent();

            color_boton_activo = new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#4CAF50"));
            color_texto_boton_activo = System.Windows.Media.Brushes.Black;
            es_posible_salir_tarea = true;
            tarea_ejecutandose = "";
            this.WindowState = WindowState.Maximized;

            string RutaArchivosConfiguracion = Directory.GetCurrentDirectory() + Path.DirectorySeparatorChar + "conf";
            string RutaArchivosCapturas = Directory.GetCurrentDirectory() + Path.DirectorySeparatorChar + "capturas";
            string RutaArchivosLogs = Directory.GetCurrentDirectory() + Path.DirectorySeparatorChar + "logs";
            

            if (!Directory.Exists(RutaArchivosLogs))
            {
                Directory.CreateDirectory(RutaArchivosLogs);
                logger = new AppLogger(RutaArchivosLogs, $"{System.DateTime.Now:dd_MM_yyyy_HH_mm_ss}.log", LogLevel.Debug);
                logger.Debug($"Creado directorio de archivos de log: {RutaArchivosLogs}");
            }
            else
            {
                logger = new AppLogger(RutaArchivosLogs, $"{System.DateTime.Now:dd_MM_yyyy_HH_mm_ss}.log", LogLevel.Debug);
            }


            if (!Directory.Exists(RutaArchivosConfiguracion))
            {
                Directory.CreateDirectory(RutaArchivosConfiguracion);
                logger.Debug($"Creado directorio de archivos de configuración: {RutaArchivosConfiguracion}");
            }
            if (!Directory.Exists(RutaArchivosCapturas))
            {
                Directory.CreateDirectory(RutaArchivosCapturas);
                logger.Debug($"Creado directorio de archivos de capturas: {RutaArchivosCapturas}");
            }


            CancellationTokenSource? _cts;
            Task? Procesocomprobardispositivo;
            _cts = new CancellationTokenSource();
            Procesocomprobardispositivo = Task.Run(() => Procesocomprobardispositivo_DoWork(_cts.Token));
        }





        async void Procesocomprobardispositivo_DoWork(CancellationToken token)
        {
            // Detecta si existe un dispositivo AD7606 y en ese caso habilita los botones de captura y Pseudoosciloscopio
            try
            {
                var scan = new ScanContext();
                Dictionary<string, string> dictdev;
                bool primero = true;
                bool encontrado = false;

                int num_intento = 1;
                while ((num_intento <= NUM_INTENTOS) && !encontrado)
                {
                    this.Dispatcher.Invoke(new Action(() => { Textblock_detectado_dispositivo.Text = $"(*) Buscando dispositivos (intento {num_intento} de {NUM_INTENTOS})"; }));
                    dictdev = scan.get_dns_sd_backend_contexts();
                    if (dictdev.Count > 0)
                    {
                        foreach (var valor in dictdev)
                        {
                            if (valor.Value.Contains("ad7606-8"))
                            {
                                if (primero)
                                {
                                    this.Dispatcher.Invoke(new Action(() => { Textblock_detectado_dispositivo.Text = $"(*) Encontrados dispositivos: {valor.Key}"; }));
                                    primero = false;
                                }
                                else
                                {
                                    this.Dispatcher.Invoke(new Action(() => { Textblock_detectado_dispositivo.Text += $", {valor.Key}"; }));
                                }
                                this.Dispatcher.Invoke(new Action(() => {
                                    Textblock_detectado_dispositivo.Foreground = System.Windows.Media.Brushes.Green;
                                    btnCapturaEventos.IsEnabled = true;
                                    btnPseudoOsciloscopio.IsEnabled = true;
                                }));
                                Dispositivos.Add(valor.Key);
                                encontrado = true;
                                //break;
                            }
                        }
                        this.Dispatcher.Invoke(new Action(() => { logger.Info(Textblock_detectado_dispositivo.Text); }));
                    }
                    if (!encontrado)
                    {
                        num_intento++;
                        await Task.Delay(100);
                    }
                }

                if (!encontrado)
                {
                    // No ha encontrado dispositivo. En ocasiones es por la resolución del nombre de la rpi y problemas con el mDNS. Problema de Windows.
                    // Busco la IP dentro de mi rango para ver si contesta alguna IP al puerto 30431
                    var scanner = new IioScanner();
                    this.Dispatcher.Invoke(new Action(() => { Textblock_detectado_dispositivo.Text = $"(*) Buscando IP's de dispositivos....";  }));
                    List<string> ips = scanner.ObtenerRaizIP();


                    foreach (var ip in ips)
                    {
                        string resultado = await scanner.BuscarRaspberryIioAsync(ip);
                        if (resultado != null)
                        {
                            Dispositivos.Add(resultado);
                        }
                    }

                    if (Dispositivos.Count > 0)
                    {
                        // Detectados dispositivos
                        this.Dispatcher.Invoke(new Action(() => {
                            if (Dispositivos.Count == 1) Textblock_detectado_dispositivo.Text = $"(*) Encontrado dispositivo: [{string.Join(" , ", Dispositivos)}]";
                            else Textblock_detectado_dispositivo.Text = $"(*) Encontrados dispositivos: {Dispositivos.ToString()}";
                            Textblock_detectado_dispositivo.Foreground = System.Windows.Media.Brushes.Green;
                            btnCapturaEventos.IsEnabled = true;
                            btnPseudoOsciloscopio.IsEnabled = true;
                        }));

                        for (int i = 0; i < Dispositivos.Count; i++)
                        {
                            Dispositivos[i] = "ip:" + Dispositivos[i];
                        }
                        this.Dispatcher.Invoke(new Action(() => { logger.Info(Textblock_detectado_dispositivo.Text); }));
                    }
                    else
                    {
                        // No detecto ningun dispositivo. 
                        // Oferto la opción de habilitar botones por si acaso funciona con IP directa
                        this.Dispatcher.Invoke(new Action(() => { logger.Info("No se ha detectado dispositivo"); }));
                        this.Dispatcher.Invoke(new Action(() =>
                        {
                            Textblock_detectado_dispositivo.Text = "(*) No se ha detectado dispositivo.";
                            if (MessageBox.Show("No se han encontrado dispositivos. Puede que funcione con IP directa.\n ¿Quieres habilitar la opcion de capturar?", "Advertencia", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                            {
                                Textblock_detectado_dispositivo.Foreground = System.Windows.Media.Brushes.Red;
                                btnCapturaEventos.IsEnabled = true;
                                btnPseudoOsciloscopio.IsEnabled = true;
                            }
                        }));
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error durante la detección de dispositivos: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                this.Dispatcher.Invoke(new Action(() => { logger.Error("Error durante la detección de dispositivos: " + ex.Message); }));
                this.Dispatcher.Invoke(new Action(() =>
                {
                    Textblock_detectado_dispositivo.Text = "(*) No se ha detectado dispositivo.";
                    Textblock_detectado_dispositivo.Foreground = System.Windows.Media.Brushes.Red;
                    btnCapturaEventos.IsEnabled = true;
                    btnPseudoOsciloscopio.IsEnabled = true;
                }));
            }
        }






        private void btnPseudoOsciloscopio_Click(object sender, RoutedEventArgs e)
        {
            // La parte inferior de la ventana cargará la vista de Pseudo Osciloscopio
            if (es_posible_salir_tarea)
            {
                if (tarea_ejecutandose != "PseudoOsciloscopio")
                {
                    btnPseudoOsciloscopio.Background = color_boton_activo;
                    btnPseudoOsciloscopio.Foreground = color_texto_boton_activo;

                    btnCapturaEventos.ClearValue(Button.BackgroundProperty);
                    btnCapturaEventos.ClearValue(Button.ForegroundProperty);

                    btnAbrirEventos.ClearValue(Button.BackgroundProperty);
                    btnAbrirEventos.ClearValue(Button.ForegroundProperty);

                    // Para evitar problemas me desuscribo de los eventos de pasar mensajes al log
                    if (AreaPrincipal.Content is VentanaCapturar vc)
                        vc.Escribir_Log -= Funcion_Escribir_Log;

                    if (AreaPrincipal.Content is ControlVerGraficas cvg)
                        cvg.Escribir_Log -= Funcion_Escribir_Log;

                    if (AreaPrincipal.Content is VentanaPseudoOsciloscopio vpo)
                        vpo.Escribir_Log -= Funcion_Escribir_Log;


                    if (AreaPrincipal.Content is IDisposable disposable)
                        disposable.Dispose();
                    tarea_ejecutandose = "PseudoOsciloscopio";
                    es_posible_salir_tarea = true;
                    AreaPrincipal.Content = new VentanaPseudoOsciloscopio();

                    // Me suscribo de los eventos de pasar mensajes al log
                    if (AreaPrincipal.Content is VentanaPseudoOsciloscopio vpo2)
                        vpo2.Escribir_Log += Funcion_Escribir_Log;

                    logger.Debug("Seleccionado PseudoOsciloscopio");
                }
            }
            else
            {
                // No se puede salir de la tarea porque se está capturando
                MessageBox.Show("Se está capturando y no se puede cambiar de tarea.", "No es posible cambiar de tarea", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }



        private void btnCapturaEventos_Click(object sender, RoutedEventArgs e)
        {
            // La parte inferior de la ventana cargará la vista de Capturar Eventos
            if (es_posible_salir_tarea)
            {
                if (tarea_ejecutandose != "Capturar")
                {
                    btnPseudoOsciloscopio.ClearValue(Button.BackgroundProperty);
                    btnPseudoOsciloscopio.ClearValue(Button.ForegroundProperty);

                    btnCapturaEventos.Background = color_boton_activo;
                    btnCapturaEventos.Foreground = color_texto_boton_activo;

                    btnAbrirEventos.ClearValue(Button.BackgroundProperty);
                    btnAbrirEventos.ClearValue(Button.ForegroundProperty);

                    // Para evitar problemas me desuscribo de los eventos de pasar mensajes al log
                    if (AreaPrincipal.Content is VentanaCapturar vc)
                        vc.Escribir_Log -= Funcion_Escribir_Log;

                    if (AreaPrincipal.Content is ControlVerGraficas cvg)
                        cvg.Escribir_Log -= Funcion_Escribir_Log;

                    if (AreaPrincipal.Content is VentanaPseudoOsciloscopio vpo)
                        vpo.Escribir_Log -= Funcion_Escribir_Log;

                    if (AreaPrincipal.Content is IDisposable disposable)
                        disposable.Dispose();
                    tarea_ejecutandose = "Capturar";
                    es_posible_salir_tarea = true;
                    AreaPrincipal.Content = new VentanaCapturar();

                    // Me suscribo de los eventos de pasar mensajes al log
                    if (AreaPrincipal.Content is VentanaCapturar vc2)
                        vc2.Escribir_Log += Funcion_Escribir_Log;

                    logger.Debug("Seleccionada Ventana de capturar");
                }
            }
            else
            {
                // No se puede salir de la tarea porque se está capturando
                MessageBox.Show("Se está capturando y no se puede cambiar de tarea.", "No es posible cambiar de tarea", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }




        private void btnAbrirEventos_Click(object sender, RoutedEventArgs e)
        {
            // La parte inferior de la ventana cargará la vista de abrir eventos
            if (es_posible_salir_tarea)
            {
                if (tarea_ejecutandose != "Graficas")
                {
                    btnPseudoOsciloscopio.ClearValue(Button.BackgroundProperty);
                    btnPseudoOsciloscopio.ClearValue(Button.ForegroundProperty);

                    btnCapturaEventos.ClearValue(Button.BackgroundProperty);
                    btnCapturaEventos.ClearValue(Button.ForegroundProperty);

                    btnAbrirEventos.Background = color_boton_activo;
                    btnAbrirEventos.Foreground = color_texto_boton_activo;


                    // Para evitar problemas me desuscribo de los eventos de pasar mensajes al log
                    if (AreaPrincipal.Content is VentanaCapturar vc)
                        vc.Escribir_Log -= Funcion_Escribir_Log;

                    if (AreaPrincipal.Content is ControlVerGraficas cvg)
                        cvg.Escribir_Log -= Funcion_Escribir_Log;

                    if (AreaPrincipal.Content is VentanaPseudoOsciloscopio vpo)
                        vpo.Escribir_Log -= Funcion_Escribir_Log;


                    if (AreaPrincipal.Content is IDisposable disposable)
                        disposable.Dispose();
                    tarea_ejecutandose = "Graficas";
                    es_posible_salir_tarea = true;
                    AreaPrincipal.Content = new ControlVerGraficas();

                    // Me suscribo de los eventos de pasar mensajes al log
                    if (AreaPrincipal.Content is ControlVerGraficas cvg2)
                        cvg2.Escribir_Log += Funcion_Escribir_Log;

                    logger.Debug("Seleccionada Ventana visualización de eventos");
                }
            }
            else
            {
                // No se puede salir de la tarea porque se está capturando
                MessageBox.Show("Se está capturando y no se puede cambiar de tarea.", "No es posible cambiar de tarea", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }


        private void BtnSalir_Click(object sender, RoutedEventArgs e)
        {
            if (es_posible_salir_tarea)
            {
                // Salir del programa
                System.Windows.Application.Current.Shutdown();
                logger.Debug("Se ha pulsado salir de la aplicación");
            }
            else
            {
                // No se puede salir de la tarea porque se está capturando
                MessageBox.Show("Se está capturando y no se puede salir.", "No es posible salir.", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }


        public void Resetear_botones()
        {
            tarea_ejecutandose = "";
            es_posible_salir_tarea = true;
            // Restituye los botones de las tareas a su aspecto original
            btnPseudoOsciloscopio.ClearValue(Button.BackgroundProperty);
            btnPseudoOsciloscopio.ClearValue(Button.ForegroundProperty);

            btnCapturaEventos.ClearValue(Button.BackgroundProperty);
            btnCapturaEventos.ClearValue(Button.ForegroundProperty);

            btnAbrirEventos.ClearValue(Button.BackgroundProperty);
            btnAbrirEventos.ClearValue(Button.ForegroundProperty);
        }


        private void Funcion_Escribir_Log(string tipo, string datos)
        {
            // Funcion para que los controles descendientes puedan mandar mensajes al log que gestiona mainWindow
            switch (tipo)
            {
                case "Info":
                    logger.Info(datos);
                    break;

                case "Debug":
                    logger.Debug(datos);
                    break;

                case "Warning":
                    logger.Warning(datos);
                    break;

                case "Error":
                    logger.Error(datos);
                    break;

                case "Critical":
                    logger.Critical(datos);
                    break;
            }
        }
    }
}
