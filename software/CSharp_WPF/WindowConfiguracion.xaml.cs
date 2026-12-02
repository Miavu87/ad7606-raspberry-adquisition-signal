#pragma warning disable CA1416
#pragma warning disable IDE0090
#pragma warning disable IDE0044
#pragma warning disable IDE0028


using iio;
using Microsoft.Win32;
using OpenTK.Audio.OpenAL;
using ScottPlot;
using SharpConfig;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.Linq;
using System.Runtime.Intrinsics.X86;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using Configuration = SharpConfig.Configuration;
using Path = System.IO.Path;

namespace Captura_Eventos_AD7606
{
    /// <summary>
    /// Lógica de interacción para Window1.xaml
    /// </summary>
    public partial class WindowConfiguracion : Window
    {
        // VARIABLES
        //IniFile MiConfiguracion;
        Configuration MiConfiguracion;
        private ConfiguracionMedidas configuracion_original;                        // Para controlar si ha habido cambios
        public ConfiguracionMedidas configuracion { get; private set; }
        public string archivo_configuracion { get; private set; }                   // Para poder leerlo desde fuera
        private string RutaArchivosConfiguracion = "";


        public WindowConfiguracion(ConfiguracionMedidas conf, String archivo_configuracion)
        {
            // Puedo recibir la configuracion (si ya es la segunda vez que se viene por aqui)
            // Se recibirá el archivo de configuración si se vuelve aqui habiendolo establecido para proponer fguardarlo en el mismo sitio
            InitializeComponent();
            configuracion = new ConfiguracionMedidas();
            configuracion_original = new ConfiguracionMedidas();
            if (conf != null)
            {
                configuracion.CopiarDesde(conf);
                configuracion_original.CopiarDesde(conf);
            }
            if (!string.IsNullOrWhiteSpace(archivo_configuracion))
                TextBox_Archivo.Text = archivo_configuracion;
        }


        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            if (configuracion != null)
            {
                // Se ha pasado una configuracion (previa)
                // Pasar la configuracion a los campos de texto
                TextBox_ruta_capturas.Text = configuracion.ruta_capturas;
                TextBox_uri.Text = configuracion.uri;
                TextBox_tipo_placa.Text = configuracion.TipoPlaca;
                TextBox_tipo_medida.Text = configuracion.TipoMedida;
                TextBox_ComprimirCapturas.Text = configuracion.ComprimirCapturas.ToString();
                TextBox_SegundosBuffer.Text = configuracion.SegundosBuffer.ToString().Replace(',', '.');

                TextBox_Canales.Text = "[" + string.Join(", ", configuracion.Canales) + "]";
                TextBox_CanalesDiferenciales.Text = "[" + string.Join(", ", configuracion.CanalesDiferenciales.Select(lista => $"[{string.Join(", ", lista)}]")) + "]";
                TextBox_CanalesIntensidad.Text = "[" + string.Join(", ", configuracion.CanalesIntensidad) + "]";
                TextBox_OffsetCanales.Text = "[" + string.Join("; ", configuracion.OffsetCanales) + "]";
                TextBox_OffsetCanales.Text = TextBox_OffsetCanales.Text.Replace(',', '.');
                TextBox_OffsetCanales.Text = TextBox_OffsetCanales.Text.Replace(';', ',');
                TextBox_Oversampling.Text = configuracion.Oversampling.ToString();
                TextBox_transformacionTensionIntensidad.Text = "[" + string.Join("; ", configuracion.transformacionTensionIntensidad) + "]";
                TextBox_transformacionTensionIntensidad.Text = TextBox_transformacionTensionIntensidad.Text.Replace(',', '.');
                TextBox_transformacionTensionIntensidad.Text = TextBox_transformacionTensionIntensidad.Text.Replace(';', ',');
                TextBox_transformacionTensionReal.Text = "[" + string.Join("; ", configuracion.transformacionTensionReal) + "]";
                TextBox_transformacionTensionReal.Text = TextBox_transformacionTensionReal.Text.Replace(',', '.');
                TextBox_transformacionTensionReal.Text = TextBox_transformacionTensionReal.Text.Replace(';', ',');
                TextBox_CalcularRMS.Text = "[" + string.Join(", ", configuracion.CalcularRMS) + "]";
                TextBox_ValoresConsiderarVariacion.Text = "[" + string.Join("; ", configuracion.ValoresConsiderarVariacion) + "]";
                TextBox_ValoresConsiderarVariacion.Text = TextBox_ValoresConsiderarVariacion.Text.Replace(',', '.');
                TextBox_ValoresConsiderarVariacion.Text = TextBox_ValoresConsiderarVariacion.Text.Replace(';', ',');

                TextBox_UmbralesEventos.Text = "[" + string.Join("; ", configuracion.UmbralesEventos) + "]";
                TextBox_UmbralesEventos.Text = TextBox_UmbralesEventos.Text.Replace(',', '.');
                TextBox_UmbralesEventos.Text = TextBox_UmbralesEventos.Text.Replace(';', ',');
                TextBox_TiempoCapturaEventos.Text = configuracion.TiempoCapturaEventos.ToString();
                TextBox_TiempoCapturaPostEventos.Text = configuracion.TiempoCapturaPostEventos.ToString();
                TextBox_GrabarEstadoCanales.Text = configuracion.GrabarEstadoCanales.ToString();

                TextBox_GrabarVariaciones.Text = configuracion.GrabarVariaciones.ToString();
                TextBox_MilisegundosEntreMedidas.Text = configuracion.MilisegundosEntreMedidas.ToString();

                TextBox_MilisegundosOnda.Text = configuracion.MilisegundosOnda.ToString();
                TextBox_MilisegundosBuffer.Text = configuracion.MilisegundosBuffer.ToString();


                // A los campos que son ComboBox les asigno las opciones de posible eleccion
                //CancellationTokenSource? _cts;
                //Task? Procesocomprobardispositivo;
                //_cts = new CancellationTokenSource();
                //Procesocomprobardispositivo = Task.Run(() => Procesocomprobardispositivo_DoWork(_cts.Token));


                var ComboBox = (ComboBox)this.FindName("TextBox_uri");
                var mainWin = Application.Current.MainWindow as MainWindow;

                if (mainWin != null)
                {
                    ComboBox.ItemsSource = mainWin.Dispositivos;
                }

                ComboBox = (ComboBox)this.FindName("TextBox_tipo_placa");
                ComboBox.ItemsSource = new List<string>
                {
                    "Versión 1",
                    "Versión 5",
                    "Versión 106"
                };



                ComboBox = (ComboBox)this.FindName("TextBox_tipo_medida");
                ComboBox.ItemsSource = new List<string>
                {
                    "Eventos",
                    "Continua"
                };

                ComboBox = (ComboBox)this.FindName("TextBox_ComprimirCapturas");
                ComboBox.ItemsSource = new List<string>
                {
                    "True",
                    "False"
                };

                ComboBox = (ComboBox)this.FindName("TextBox_Oversampling");
                ComboBox.ItemsSource = new List<string>
                {
                    "1",
                    "2",
                    "4",
                    "8",
                    "16",
                    "32",
                    "64"
                };

                ComboBox = (ComboBox)this.FindName("TextBox_GrabarEstadoCanales");
                ComboBox.ItemsSource = new List<string>
                {
                    "True",
                    "False"
                };

                ComboBox = (ComboBox)this.FindName("TextBox_GrabarVariaciones");
                ComboBox.ItemsSource = new List<string>
                {
                    "True",
                    "False"
                };
            }             
        }





        async void Procesocomprobardispositivo_DoWork(CancellationToken token)
        {
            // Detecta si existe un distpositivo AD7606 y en ese caso habilita las opciones del combobox uri
            try
            {
                const int NUM_INTENTOS = 5;                         // Numero de intentos de encontrar dispositivo
                var scan = new ScanContext();
                Dictionary<string, string> dictdev;
                bool encontrado = false;
                List<string> Opcions_uri = new List<string>();

                int num_intento = 1;
                while ((num_intento <= NUM_INTENTOS) && !encontrado)
                {
                    dictdev = scan.get_dns_sd_backend_contexts();
                    if (dictdev.Count > 0)
                    {

                        foreach (var valor in dictdev)
                        {
                            if (valor.Value.Contains("ad7606-8"))
                            {
                                Opcions_uri.Add(valor.Key);

                                encontrado = true;
                                break;
                            }
                        }
                    }
                    num_intento++;
                    await Task.Delay(100);
                }
                this.Dispatcher.Invoke(new Action(() => {
                    var ComboBox = (ComboBox)this.FindName("TextBox_uri");
                    ComboBox.ItemsSource = Opcions_uri;
                }));
            }
            catch (Exception ex)
            {
                Console.WriteLine("Dispositivo no encontrado. No se puede rellenar el combobox");
            }
        }




        private void Abrir_Archivo_Click(object sender, RoutedEventArgs e)
        {
            // Se solicita abrir un archivo *.ini
            if (!string.IsNullOrWhiteSpace(TextBox_Archivo.Text))
            {
                RutaArchivosConfiguracion = System.IO.Path.GetDirectoryName(TextBox_Archivo.Text);
            }
            else
            {
                RutaArchivosConfiguracion = Directory.GetCurrentDirectory() + Path.DirectorySeparatorChar + "conf";
            }

            OpenFileDialog openFileDialog = new OpenFileDialog
            {
                InitialDirectory = RutaArchivosConfiguracion,
                Title = "Seleccionar el archivo de configuración",
                CheckFileExists = true,
                CheckPathExists = true,
                DefaultExt = "ini",
                Filter = "Archivos de configuración (*.ini)|*.ini",
                FilterIndex = 2,
                RestoreDirectory = true,
                ReadOnlyChecked = true,
                ShowReadOnly = true
            };
            if (openFileDialog.ShowDialog() == true)
            {
                TextBox_Archivo.Text = openFileDialog.FileName;
                RutaArchivosConfiguracion = System.IO.Path.GetDirectoryName(openFileDialog.FileName) ?? "";                 // Si fuera nulo tomaria el valor vacío

                MiConfiguracion = Configuration.LoadFromFile(TextBox_Archivo.Text);
                Actualizar_Controles_Con_Ini();

                string resultado = Analizar_validez_datos_introducidos();
                if (resultado == "")
                {
                    // No ha habido errores al analizar los datos introducidos. Los paso a configuración
                    if (Pasar_campos_a_configuracion())
                        configuracion_original.CopiarDesde(configuracion);
                }
                else
                {
                    // Los datos del archivo no son convertibles a la variable. Errores
                    MessageBox.Show($"HAY ERRORES EN LOS DATOS DEL ARCHIVO.\nError en el campo: {resultado}.", "ERROR", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }




        private void Guardar_Archivo_Click(object sender, RoutedEventArgs e)
        {
            // Se guardará un archivo ini
            string resultado = Analizar_validez_datos_introducidos();
            if (resultado == "")
            {
                // No ha habido errores al analizar los datos introducidos. Los paso a configuración
                if (Pasar_campos_a_configuracion())
                {
                    // No ha habido errores al trasladar todo a la variable configuracion
                    SaveFileDialog saveFileDialog = new SaveFileDialog();
                    if (!string.IsNullOrWhiteSpace(TextBox_Archivo.Text))
                    {
                        // Hay especificado un archivo 
                        RutaArchivosConfiguracion = System.IO.Path.GetDirectoryName(TextBox_Archivo.Text);
                        saveFileDialog.FileName = System.IO.Path.GetFileName(TextBox_Archivo.Text);
                    }
                    else
                    {
                        RutaArchivosConfiguracion = Directory.GetCurrentDirectory() + Path.DirectorySeparatorChar + "conf";
                    }

                    saveFileDialog.InitialDirectory = RutaArchivosConfiguracion;
                    saveFileDialog.Title = "Guardar archivo de configuración de medidas";
                    saveFileDialog.Filter = "Archivos de configuración (*.ini)|*.ini";

                    if (saveFileDialog.ShowDialog() == true)
                    {
                        // Se ha pulsado guardar
                        TextBox_Archivo.Text = saveFileDialog.FileName;
                        RutaArchivosConfiguracion = System.IO.Path.GetDirectoryName(saveFileDialog.FileName) ?? "";                 // Si fuera nulo tomaria el valor vacío
                        //MiConfiguracion = Configuration.LoadFromFile(TextBox_Archivo.Text);
                        Grabar_A_Archivo_Ini(TextBox_Archivo.Text);
                        configuracion_original.CopiarDesde(configuracion);
                    }
                }
                else
                {
                    // Los datos de los campos no se han podido trasladar a configuración.
                    MessageBox.Show("Los datos figurados no se han podido trasladar a configuración.", "ERROR", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            else
            {
                // Los datos de los campos no son convertibles a la variable configuracion. Errores
                MessageBox.Show($"HAY ERRORES EN LOS DATOS DEL FORMULARIO Y NO ES UNA CONFIGURACIÓN VÁLIDA.\nError en el campo: {resultado}.", "ERROR", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }



        private void Actualizar_Controles_Con_Ini()
        {
            // Pone el estado de los controles de acuerdo a la configuración leida
            TextBox_ruta_capturas.Text = MiConfiguracion["APLICACION"]["ruta_capturas"].RawValue;
            TextBox_uri.Text = MiConfiguracion["APLICACION"]["uri"].RawValue;
            TextBox_tipo_placa.Text = MiConfiguracion["APLICACION"]["TipoPlaca"].RawValue;
            TextBox_tipo_medida.Text = MiConfiguracion["APLICACION"]["TipoMedida"].RawValue;
            TextBox_ComprimirCapturas.Text = MiConfiguracion["APLICACION"]["ComprimirCapturas"].RawValue;
            TextBox_SegundosBuffer.Text = MiConfiguracion["APLICACION"]["SegundosBuffer"].RawValue;

            TextBox_Canales.Text = MiConfiguracion["MEDIDAS"]["Canales"].RawValue;
            TextBox_CanalesDiferenciales.Text = MiConfiguracion["MEDIDAS"]["CanalesDiferenciales"].RawValue;
            TextBox_CanalesIntensidad.Text = MiConfiguracion["MEDIDAS"]["CanalesIntensidad"].RawValue;
            TextBox_OffsetCanales.Text = MiConfiguracion["MEDIDAS"]["OffsetCanales"].RawValue;
            TextBox_Oversampling.Text = MiConfiguracion["MEDIDAS"]["Oversampling"].RawValue;
            TextBox_transformacionTensionIntensidad.Text = MiConfiguracion["MEDIDAS"]["transformacionTensionIntensidad"].RawValue;
            TextBox_transformacionTensionReal.Text = MiConfiguracion["MEDIDAS"]["transformacionTensionReal"].RawValue;
            TextBox_CalcularRMS.Text = MiConfiguracion["MEDIDAS"]["CalcularRMS"].RawValue;
            TextBox_ValoresConsiderarVariacion.Text = MiConfiguracion["MEDIDAS"]["ValoresConsiderarVariacion"].RawValue;

            TextBox_UmbralesEventos.Text = MiConfiguracion["MEDIDAS_EVENTOS"]["UmbralesEventos"].RawValue;
            TextBox_TiempoCapturaEventos.Text = MiConfiguracion["MEDIDAS_EVENTOS"]["TiempoCapturaEventos"].RawValue;
            TextBox_TiempoCapturaPostEventos.Text = MiConfiguracion["MEDIDAS_EVENTOS"]["TiempoCapturaPostEventos"].RawValue;
            TextBox_GrabarEstadoCanales.Text = MiConfiguracion["MEDIDAS_EVENTOS"]["GrabarEstadoCanales"].RawValue;

            TextBox_GrabarVariaciones.Text = MiConfiguracion["MEDIDAS_CONTINUA"]["GrabarVariaciones"].RawValue;
            TextBox_MilisegundosEntreMedidas.Text = MiConfiguracion["MEDIDAS_CONTINUA"]["MilisegundosEntreMedidas"].RawValue;

            TextBox_MilisegundosOnda.Text = MiConfiguracion["PSEUDO_OSCILOSCOPIO"]["MilisegundosOnda"].RawValue;
            TextBox_MilisegundosBuffer.Text = MiConfiguracion["PSEUDO_OSCILOSCOPIO"]["MilisegundosBuffer"].RawValue;
        }




        private void Aceptar_Click(object sender, RoutedEventArgs e)
        {
            // Intentaré construir la variable configuracion de la clase Configuracion
            string resultado = Analizar_validez_datos_introducidos();
            if (resultado == "")
            {
                // No ha habido errores al analizar los datos introducidos. Los paso a configuración
                if (Pasar_campos_a_configuracion())
                {
                    // No ha habido errores al trasladar todo a la variable configuracion
                    //if (configuracion != configuracion_original)
                    if (!configuracion.EsIgual(configuracion_original))
                    {
                        // Ha habido cambios
                        var grabar = MessageBox.Show("Han cambiado los datos y no se ha guardado. ¿Desea salir sin guardar?", "Confirmar la salida", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                        if (grabar == MessageBoxResult.Yes)
                        {
                            // Elijo salir pese a que no se han guardado los datos
                            TextBox_Archivo.Text = "";
                            archivo_configuracion = TextBox_Archivo.Text;
                            DialogResult = true;
                        }
                    }
                    else
                    {
                        // no ha habido cambios en los datos del formulario
                        archivo_configuracion = TextBox_Archivo.Text;
                        DialogResult = true;
                    }
                }
                else
                {
                    // Los datos de los campos no se han podido trasladar a configuración.
                    MessageBox.Show("Los datos figurados no se han podido trasladar a configuración.", "ERROR", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            else
            {
                // Los datos de los campos no son convertibles a la variable configuracion. Errores
                MessageBox.Show($"HAY ERRORES EN LOS DATOS DEL FORMULARIO Y NO ES UNA CONFIGURACIÓN VÁLIDA.\nError en el campo: {resultado}.", "ERROR", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }


        private void Seleccionar_Directorio_Capturas_Click(object sender, RoutedEventArgs e)
        {
            // Seleccionar la ruta de grabado de capturas por dialogo
            OpenFolderDialog dialog = new OpenFolderDialog();
            string? cadena;

            cadena = TextBox_ruta_capturas.Text;
            if (string.IsNullOrEmpty(cadena))
            {
                cadena = Path.GetFullPath("capturas");
            }
            else
            {
                // Puede que el campo tenga valores para linux(/) en lugar de para Windows (\). Intento compatibilizarlo
                // Reemplazar cualquier barra por el separador del sistema
                cadena = cadena.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);

                if (cadena[^1] == Path.DirectorySeparatorChar) cadena = cadena.Remove(cadena.Length - 1);          // Si la ruta acaba en caracter separador lo descarto
                                                                                                                   // Trato posibles rutas relativas.
                if (!(!string.IsNullOrEmpty(cadena) && Path.IsPathRooted(cadena)))
                {
                    // No es absoluta.
                    cadena = Path.GetFullPath(cadena);
                }

                if (cadena[^1] != Path.DirectorySeparatorChar)
                {
                    cadena += Path.DirectorySeparatorChar;

                }
            }



            if (cadena[^1] != Path.DirectorySeparatorChar)
            {
                cadena += Path.DirectorySeparatorChar;
            }

            dialog.InitialDirectory = cadena;
            dialog.Title = "Selecciona una carpeta de grabacion de las capturas";
            dialog.Multiselect = false; // Solo una carpeta

            if (dialog.ShowDialog() == true)
            {
                string rutaSeleccionada = dialog.FolderName;
                // Usa la ruta aquí, por ejemplo, en un TextBox
                TextBox_ruta_capturas.Text = rutaSeleccionada;
            }
        }




        private void Ayuda_transformacionTensionReal_Click(object sender, RoutedEventArgs e)
        {
            WindowAyudaConfiguracion wdwAyudaConfiguracion = new WindowAyudaConfiguracion();
            bool? resultado = wdwAyudaConfiguracion.ShowDialog();
        }




        private void Cancelar_Click(object sender, RoutedEventArgs e)
        {
            //this.Close();
            DialogResult = false;
        }

        public void Grabar_A_Archivo_Ini(string archivo)
        {
            // Los campos de la vista los traslada al archivo INI
            if (MiConfiguracion == null) MiConfiguracion = new Configuration();
            MiConfiguracion["APLICACION"]["ruta_capturas"].RawValue = TextBox_ruta_capturas.Text;
            MiConfiguracion["APLICACION"]["uri"].RawValue = TextBox_uri.Text;
            MiConfiguracion["APLICACION"]["TipoPlaca"].RawValue = TextBox_tipo_placa.Text;
            MiConfiguracion["APLICACION"]["TipoMedida"].RawValue = TextBox_tipo_medida.Text;
            MiConfiguracion["APLICACION"]["ComprimirCapturas"].RawValue = TextBox_ComprimirCapturas.Text;
            MiConfiguracion["APLICACION"]["SegundosBuffer"].RawValue = TextBox_SegundosBuffer.Text;

            MiConfiguracion["MEDIDAS"]["Canales"].RawValue = TextBox_Canales.Text;
            MiConfiguracion["MEDIDAS"]["CanalesDiferenciales"].RawValue = TextBox_CanalesDiferenciales.Text;
            MiConfiguracion["MEDIDAS"]["CanalesIntensidad"].RawValue = TextBox_CanalesIntensidad.Text;
            MiConfiguracion["MEDIDAS"]["OffsetCanales"].RawValue = TextBox_OffsetCanales.Text;
            MiConfiguracion["MEDIDAS"]["Oversampling"].RawValue = TextBox_Oversampling.Text;
            MiConfiguracion["MEDIDAS"]["transformacionTensionIntensidad"].RawValue = TextBox_transformacionTensionIntensidad.Text;
            MiConfiguracion["MEDIDAS"]["transformacionTensionReal"].RawValue = TextBox_transformacionTensionReal.Text;
            MiConfiguracion["MEDIDAS"]["CalcularRMS"].RawValue = TextBox_CalcularRMS.Text;
            MiConfiguracion["MEDIDAS"]["ValoresConsiderarVariacion"].RawValue = TextBox_ValoresConsiderarVariacion.Text;

            MiConfiguracion["MEDIDAS_EVENTOS"]["UmbralesEventos"].RawValue = TextBox_UmbralesEventos.Text;
            MiConfiguracion["MEDIDAS_EVENTOS"]["TiempoCapturaEventos"].RawValue = TextBox_TiempoCapturaEventos.Text;
            MiConfiguracion["MEDIDAS_EVENTOS"]["TiempoCapturaPostEventos"].RawValue = TextBox_TiempoCapturaPostEventos.Text;
            MiConfiguracion["MEDIDAS_EVENTOS"]["GrabarEstadoCanales"].RawValue = TextBox_GrabarEstadoCanales.Text;

            MiConfiguracion["MEDIDAS_CONTINUA"]["GrabarVariaciones"].RawValue = TextBox_GrabarVariaciones.Text;
            MiConfiguracion["MEDIDAS_CONTINUA"]["MilisegundosEntreMedidas"].RawValue = TextBox_MilisegundosEntreMedidas.Text;

            MiConfiguracion["PSEUDO_OSCILOSCOPIO"]["MilisegundosOnda"].RawValue = TextBox_MilisegundosOnda.Text;
            MiConfiguracion["PSEUDO_OSCILOSCOPIO"]["MilisegundosBuffer"].RawValue = TextBox_MilisegundosBuffer.Text;

            MiConfiguracion.SaveToFile(archivo);
        }


        /// <summary>
        /// A partir de los campos de texto lo almacena en la variable configuracion (de la clase ConfiguracionMedidas)
        /// Previamente se han analizado los datos por lo que aqui no se dudan ya de los datos
        /// </summary>
        /// <returns>Devuelve false si no ha sido posible (excepcion)</returns>
        private bool Pasar_campos_a_configuracion()
        {
            // A partir de los campos de texto lo almacena en la variable configuracion (de la clase ConfiguracionMedidas)
            // Previamente se han analizado los datos por lo que aqui no se dudan ya de los datos
            // Devuelve false si no ha sido posible (sobre todo directorio que no existe).
            String? cadena = "";
            bool resultado;
            String[] elementos;

            try
            {
                // Proceso los datos del formulario
                cadena = TextBox_ruta_capturas.Text;
                // Puede que el CONFIG.ini tenga valores para linux(/) en lugar de para Windows (\). Intento compatibilizarlo
                // Reemplazar cualquier barra por el separador del sistema
                if (!string.IsNullOrEmpty(cadena))
                {
                    cadena = cadena.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
                    if (cadena[^1] == Path.DirectorySeparatorChar) cadena = cadena.Remove(cadena.Length - 1);          // Si la ruta acaba en caracter separador lo descarto
                                                                                                                       // Trato posibles rutas relativas.
                    if (!Path.IsPathRooted(cadena))
                    {
                        // No es absoluta.
                        cadena = Path.GetFullPath(cadena);
                    }

                    configuracion.ruta_capturas = cadena;
                }
                else configuracion.ruta_capturas = Path.GetFullPath("capturas");        // Si la cadena esta vacía tomo el directorio por defecto

                configuracion.uri = TextBox_uri.Text;
                configuracion.TipoPlaca = TextBox_tipo_placa.Text;
                configuracion.TipoMedida = TextBox_tipo_medida.Text;

                cadena = TextBox_ComprimirCapturas.Text;
                bool.TryParse(cadena, out resultado);
                configuracion.ComprimirCapturas = resultado;

                cadena = TextBox_SegundosBuffer.Text;
                configuracion.SegundosBuffer = double.Parse(cadena.Replace(".", ","));

                cadena = TextBox_Canales.Text;
                configuracion.Canales.Clear();
                cadena = cadena.Replace("[", "");
                cadena = cadena.Replace("]", "");
                elementos = cadena.Split(",", StringSplitOptions.RemoveEmptyEntries);
                foreach (string Item in elementos)
                {
                    configuracion.Canales.Add(int.Parse(Item));
                }

                cadena = TextBox_CanalesDiferenciales.Text;
                configuracion.CanalesDiferenciales.Clear();
                if (cadena != "[]")
                {
                    configuracion.CanalesDiferenciales = JsonSerializer.Deserialize<List<int[]>>(cadena);
                }

                cadena = TextBox_CanalesIntensidad.Text;
                configuracion.CanalesIntensidad.Clear();
                cadena = cadena.Replace("[", "");
                cadena = cadena.Replace("]", "");
                elementos = cadena.Split(",", StringSplitOptions.RemoveEmptyEntries);
                foreach (string Item in elementos)
                {
                    configuracion.CanalesIntensidad.Add(int.Parse(Item));
                }

                cadena = TextBox_OffsetCanales.Text;
                configuracion.OffsetCanales.Clear();
                cadena = cadena.Replace("[", "");
                cadena = cadena.Replace("]", "");
                cadena = cadena.Replace(",", ";");
                cadena = cadena.Replace(".", ",");
                elementos = cadena.Split(";", StringSplitOptions.RemoveEmptyEntries);
                foreach (string Item in elementos)
                {
                    configuracion.OffsetCanales.Add(double.Parse(Item));
                }

                cadena = TextBox_Oversampling.Text;
                configuracion.Oversampling = int.Parse(cadena);

                cadena = TextBox_transformacionTensionIntensidad.Text;
                configuracion.transformacionTensionIntensidad.Clear();
                cadena = cadena.Replace("[", "");
                cadena = cadena.Replace("]", "");
                cadena = cadena.Replace(",", ";");
                cadena = cadena.Replace(".", ",");
                elementos = cadena.Split(";", StringSplitOptions.RemoveEmptyEntries);
                foreach (string Item in elementos)
                {
                    configuracion.transformacionTensionIntensidad.Add(double.Parse(Item));
                }

                cadena = TextBox_transformacionTensionReal.Text;
                configuracion.transformacionTensionReal.Clear();
                cadena = cadena.Replace("[", "");
                cadena = cadena.Replace("]", "");
                cadena = cadena.Replace(",", ";");
                cadena = cadena.Replace(".", ",");
                elementos = cadena.Split(";", StringSplitOptions.RemoveEmptyEntries);
                foreach (string Item in elementos)
                {
                    configuracion.transformacionTensionReal.Add(double.Parse(Item));
                }

                cadena = TextBox_CalcularRMS.Text;
                configuracion.CalcularRMS.Clear();
                cadena = cadena.Replace("[", "");
                cadena = cadena.Replace("]", "");
                cadena = cadena.Replace(",", ";");
                cadena = cadena.Replace(".", ",");
                elementos = cadena.Split(";", StringSplitOptions.RemoveEmptyEntries);
                foreach (string Item in elementos)
                {
                    bool.TryParse(Item, out resultado);
                    configuracion.CalcularRMS.Add(resultado);
                }

                cadena = TextBox_ValoresConsiderarVariacion.Text;
                configuracion.ValoresConsiderarVariacion.Clear();
                cadena = cadena.Replace("[", "");
                cadena = cadena.Replace("]", "");
                cadena = cadena.Replace(",", ";");
                cadena = cadena.Replace(".", ",");
                elementos = cadena.Split(";", StringSplitOptions.RemoveEmptyEntries);
                foreach (string Item in elementos)
                {
                    configuracion.ValoresConsiderarVariacion.Add(double.Parse(Item));
                }

                cadena = TextBox_UmbralesEventos.Text;
                configuracion.UmbralesEventos.Clear();
                cadena = cadena.Replace("[", "");
                cadena = cadena.Replace("]", "");
                cadena = cadena.Replace(",", ";");
                cadena = cadena.Replace(".", ",");
                elementos = cadena.Split(";", StringSplitOptions.RemoveEmptyEntries);
                foreach (string Item in elementos)
                {
                    configuracion.UmbralesEventos.Add(double.Parse(Item));
                }

                cadena = TextBox_TiempoCapturaEventos.Text;
                configuracion.TiempoCapturaEventos = int.Parse(cadena);

                cadena = TextBox_TiempoCapturaPostEventos.Text;
                configuracion.TiempoCapturaPostEventos = int.Parse(cadena);

                cadena = TextBox_GrabarEstadoCanales.Text;
                bool.TryParse(cadena, out resultado);
                configuracion.GrabarEstadoCanales = resultado;

                cadena = TextBox_GrabarVariaciones.Text;
                bool.TryParse(cadena, out resultado);
                configuracion.GrabarVariaciones = resultado;

                cadena = TextBox_MilisegundosEntreMedidas.Text;
                configuracion.MilisegundosEntreMedidas = int.Parse(cadena);

                cadena = TextBox_MilisegundosOnda.Text;
                configuracion.MilisegundosOnda = int.Parse(cadena);

                cadena = TextBox_MilisegundosBuffer.Text;
                configuracion.MilisegundosBuffer = int.Parse(cadena);

                return true;  // Todo ha ido bien
            }
            catch
            {
                // Hay algun error 
                return false;
            }
        }



        /// <summary>
        /// Analiza los campos de texto para comprobar que todos son validos y pasan los controles establecidos.
        /// </summary>
        /// <returns>"" si todo ha ido bien o devuelve un texto descriptivo del campo que da error</returns>

        private string Analizar_validez_datos_introducidos()
        {
            // A partir de los campos de texto devuelve "" si todos los campos son válidos
            // Devuelve "" si no ha fallado y devuelve el valor del campo donde ha fallado la conversion
            string campo_actual = "";                       // Para poder comprobar donde ha fallado
            String? cadena = "";
            bool resultado;
            double num_double = 0.0;
            int num_int = 0;

            try
            {
                // Proceso los datos del formulario
                String[] elementos;

                campo_actual = "Ruta capturas";
                cadena = TextBox_ruta_capturas.Text;
                // Puede que el CONFIG.ini tenga valores para linux(/) en lugar de para Windows (\). Intento compatibilizarlo
                // Reemplazar cualquier barra por el separador del sistema
                if (!string.IsNullOrEmpty(cadena))
                {
                    cadena = cadena.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
                    if (cadena[^1] == Path.DirectorySeparatorChar) cadena = cadena.Remove(cadena.Length - 1);          // Si la ruta acaba en caracter separador lo descarto
                                                                                                                       // Trato posibles rutas relativas.
                    if (!Path.IsPathRooted(cadena))
                    {
                        // No es absoluta.
                        cadena = Path.GetFullPath(cadena);
                    }

                    if (!Directory.Exists(cadena))
                    {
                        if (MessageBox.Show("El directorio para capturas no existe. ¿Crear el directorio?", "Información", MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
                        {
                            Directory.CreateDirectory(cadena);
                            configuracion.ruta_capturas = cadena;
                        }
                        else return campo_actual;
                    }
                }

                campo_actual = "uri";
                cadena = TextBox_uri.Text;
                if (string.IsNullOrEmpty(cadena)) return campo_actual;
                configuracion.uri = cadena;

                campo_actual = "Tipo de Placa";
                cadena = TextBox_tipo_placa.Text;
                if (string.IsNullOrEmpty(cadena)) return campo_actual;
                cadena = cadena.ToLower();
                if ((cadena != "versión 1") && (cadena != "versión 5") && (cadena != "versión 106")) return campo_actual;

                campo_actual = "Tipo de Medida";
                cadena = TextBox_tipo_medida.Text;
                if (string.IsNullOrEmpty(cadena)) return campo_actual;
                cadena = cadena.ToLower();
                if ((cadena != "eventos") && (cadena != "continua")) return campo_actual;

                campo_actual = "Comprimir capturas";
                cadena = TextBox_ComprimirCapturas.Text;
                if (string.IsNullOrEmpty(cadena)) return campo_actual;
                cadena = cadena.ToLower();
                if (!bool.TryParse(cadena, out resultado)) return campo_actual;


                campo_actual = "Segundos en el buffer";
                cadena = TextBox_SegundosBuffer.Text;
                if (string.IsNullOrEmpty(cadena)) return campo_actual;
                cadena = cadena.ToLower();
                num_double = double.Parse(cadena.Replace(".", ","));

                campo_actual = "Canales";
                cadena = TextBox_Canales.Text;
                cadena = cadena.Replace("[", "");
                cadena = cadena.Replace("]", "");
                elementos = cadena.Split(",", StringSplitOptions.RemoveEmptyEntries);
                if ((elementos.Count() == 0) || (elementos.Count() > 8)) return campo_actual;
                foreach (string Item in elementos)
                {
                    num_int = int.Parse(Item);
                    if ((num_int < 1) || (num_int > 8)) return campo_actual;
                }

                campo_actual = "Canales diferenciales";
                cadena = TextBox_CanalesDiferenciales.Text;
                if (cadena != "[]")
                {
                    var conversion = JsonSerializer.Deserialize<List<int[]>>(cadena);
                }

                campo_actual = "Canales de intensidad";
                cadena = TextBox_CanalesIntensidad.Text;
                cadena = cadena.Replace("[", "");
                cadena = cadena.Replace("]", "");
                elementos = cadena.Split(",", StringSplitOptions.RemoveEmptyEntries);
                if (elementos.Count() > 8) return campo_actual;
                foreach (string Item in elementos)
                {
                    num_int = int.Parse(Item);
                    if ((num_int < 1) || (num_int > 8)) return campo_actual;
                }

                campo_actual = "Offset de los canales";
                cadena = TextBox_OffsetCanales.Text;
                cadena = cadena.Replace("[", "");
                cadena = cadena.Replace("]", "");
                elementos = cadena.Split(",", StringSplitOptions.RemoveEmptyEntries);
                if (elementos.Count() != 8) return campo_actual;
                foreach (string Item in elementos)
                {
                    num_double = double.Parse(Item);
                }

                campo_actual = "Oversampling";
                cadena = TextBox_Oversampling.Text;
                num_int = int.Parse(cadena.Replace(".", ","));
                int[] posibilidades = { 1, 2, 4, 8, 16, 32, 64 };
                if (!Array.Exists(posibilidades, x => x == num_int)) return campo_actual;

                campo_actual = "Cof.transformación de I a Tensión";
                cadena = TextBox_transformacionTensionIntensidad.Text;
                cadena = cadena.Replace("[", "");
                cadena = cadena.Replace("]", "");
                cadena = cadena.Replace(",", ";");
                cadena = cadena.Replace(".", ",");
                elementos = cadena.Split(";", StringSplitOptions.RemoveEmptyEntries);
                if (elementos.Count() != 8) return campo_actual;
                foreach (string Item in elementos)
                {
                    num_double = double.Parse(Item);
                }

                campo_actual = "Coef. transformacion V medida a real";
                cadena = TextBox_transformacionTensionReal.Text;
                cadena = cadena.Replace("[", "");
                cadena = cadena.Replace("]", "");
                cadena = cadena.Replace(",", ";");
                cadena = cadena.Replace(".", ",");
                elementos = cadena.Split(";", StringSplitOptions.RemoveEmptyEntries);
                if (elementos.Count() != 8) return campo_actual;
                foreach (string Item in elementos)
                {
                    num_double = double.Parse(Item);
                }

                campo_actual = "Calcular RMS en estado de canales";
                cadena = TextBox_CalcularRMS.Text;
                cadena = cadena.Replace("[", "");
                cadena = cadena.Replace("]", "");
                cadena = cadena.Replace(",", ";");
                cadena = cadena.Replace(".", ",");
                elementos = cadena.Split(";", StringSplitOptions.RemoveEmptyEntries);
                if (elementos.Count() != 8) return campo_actual;
                foreach (string Item in elementos)
                {
                    if (!bool.TryParse(Item, out resultado)) return campo_actual;
                }

                campo_actual = "Valores para considerar variación";
                cadena = TextBox_ValoresConsiderarVariacion.Text;
                cadena = cadena.Replace("[", "");
                cadena = cadena.Replace("]", "");
                cadena = cadena.Replace(",", ";");
                cadena = cadena.Replace(".", ",");
                elementos = cadena.Split(";", StringSplitOptions.RemoveEmptyEntries);
                if (elementos.Count() != 8) return campo_actual;
                foreach (string Item in elementos)
                {
                    num_double = double.Parse(Item);
                    if (num_double < 0) return campo_actual;
                }

                campo_actual = "Umbrales de los eventos";
                cadena = TextBox_UmbralesEventos.Text;
                cadena = cadena.Replace("[", "");
                cadena = cadena.Replace("]", "");
                cadena = cadena.Replace(",", ";");
                cadena = cadena.Replace(".", ",");
                elementos = cadena.Split(";", StringSplitOptions.RemoveEmptyEntries);
                if (elementos.Count() != 8) return campo_actual;
                foreach (string Item in elementos)
                {
                    num_double = double.Parse(Item);
                }

                campo_actual = "Tiempo de captura de eventos";
                cadena = TextBox_TiempoCapturaEventos.Text;
                num_int = int.Parse(cadena);
                if (num_int < 0) return campo_actual;

                campo_actual = "Tiempo de captura post eventos";
                cadena = TextBox_TiempoCapturaPostEventos.Text;
                num_int = int.Parse(cadena);
                if (num_int < 0) return campo_actual;

                campo_actual = "Grabar estado de los canales";
                cadena = TextBox_GrabarEstadoCanales.Text;
                if (!bool.TryParse(cadena, out resultado)) return campo_actual;

                campo_actual = "Grabar variaciones de los canales";
                cadena = TextBox_GrabarVariaciones.Text;
                if (!bool.TryParse(cadena, out resultado)) return campo_actual;

                campo_actual = "Milisegundos entre mediciones";
                cadena = TextBox_MilisegundosEntreMedidas.Text;
                num_int = int.Parse(cadena);
                if (num_int < 100) return campo_actual;

                campo_actual = "Milisegundos de onda de osciloscopio";
                cadena = TextBox_MilisegundosOnda.Text;
                num_int = int.Parse(cadena);
                if (num_int < 1000) return campo_actual;

                campo_actual = "Milisegundos en el buffer del osciloscopio";
                cadena = TextBox_MilisegundosBuffer.Text;
                num_int = int.Parse(cadena);
                if (num_int < 100) return campo_actual;

                return "";  // Todo ha ido bien
            }
            catch
            {
                // Hay algun error en alguna conversión
                return campo_actual;
            }
        }
    }
}
