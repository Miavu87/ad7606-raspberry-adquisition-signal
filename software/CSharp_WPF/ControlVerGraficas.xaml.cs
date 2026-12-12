#pragma warning disable CA1416
#pragma warning disable IDE0090
#pragma warning disable IDE0044
#pragma warning disable IDE0028

using Microsoft.Win32;
using NumSharp;
using NumSharp.Utilities;
using ScottPlot;
using ScottPlot.Plottables;
using ScottPlot.Statistics;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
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

using Path = System.IO.Path;

namespace Captura_Eventos_AD7606
{
    /// <summary>
    /// Interaction logic for VentanaGrafico.xaml
    /// </summary>
    public partial class ControlVerGraficas : UserControl
    {
        // ############ CONSTANTES ############
        // Para calculo de RMS
        const int TIEMPO_CALCULO_RMS_MSEG = 200;                                // Tiempo de la señal que se toma para el calculo del RMS. Milisegundos hacia atras
        const double CICLOS_MINIMOS_CALCULO_RMS = 1.0;                          // Ciclos mínimos para calcular el valor RMS
        const int CICLOS_CALCULO_RMS = 3;                                       // Número de ciclos utilizados para calcular el RMS 
        const int NUMERO_PUNTOS_CALCULO_MEDIDAS_EN_BORDES = 100;                // De los puntos válidos, cuantos utiliza para rellenar el principio y el final de la curva (cuando no hay ventana suficiente para cálculo) 
        // Para calculo de frecuencia
        const double FRECUENCIA_DEFECTO = 50.0;                                 // Frecuencia para el cálculo de RMS cuando no puede puede calcular la frecuencia de una señal
        const double DURACION_MINIMA_TRAMO_PARA_CALCULO_FRECUENCIA = 0.100;     // Segundos mínimos de señal activa para poder calcular la frecuencia
        const double TIEMPO_DEBE_CAER_SEÑAL_PARA_COMSIDERAR_HA_CAIDO = 0.025;   // Tempo que debe caer la señal por debajo del umbral para considerar que ha caido
        const double COEFICIENTE_UMBRAL_RESPECTO_MAXIMO = 0.15;                 // Coeficiente que multiplicado por el máximo de la señal calcula cuanto es el el nivel para que se considere activa la señal (nivel de ruido)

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

        private string RutaArchivos = "";

        private List<double[]> Medidas = new List<double[]>();
        private List<double[]> MedidasRMS = new List<double[]>();               // Medidas en RMS. Calculadas de Medidas
        private List<double[]> MedidasOriginales = new List<double[]>();        // Medidas leidas originales para volver si no son RMS

        ConfiguracionMedidas configuracion = new ConfiguracionMedidas();        // Valores de las medidas. Obtenido del archivo NPZ



        // ############ EVENTOS ############
        public event Action<string, string> Escribir_Log;                       // Para mandar mensajes al log, que gestiona MainWindow



        public ControlVerGraficas()
        {
            InitializeComponent();
            //_mainWindow = mainWindow;
            RutaArchivos = Directory.GetCurrentDirectory() + Path.DirectorySeparatorChar + "capturas";

            TextBlock_RMS.Visibility = Visibility.Hidden;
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

            checkBoxRMSCH1.Visibility = Visibility.Hidden;
            checkBoxRMSCH2.Visibility = Visibility.Hidden;
            checkBoxRMSCH3.Visibility = Visibility.Hidden;
            checkBoxRMSCH4.Visibility = Visibility.Hidden;
            checkBoxRMSCH5.Visibility = Visibility.Hidden;
            checkBoxRMSCH6.Visibility = Visibility.Hidden;
            checkBoxRMSCH7.Visibility = Visibility.Hidden;
            checkBoxRMSCH8.Visibility = Visibility.Hidden;

            checkBoxEjes.Visibility = Visibility.Hidden;											
            checkBoxPuntos.Visibility = Visibility.Hidden;
            checkBoxCoincideCero.Visibility = Visibility.Hidden;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            //if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            //{
            //    // En Windows
            //    RutaArchivos = "C:\\";
            //}
            //else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            //{
            //    // En Unix
            //    RutaArchivos = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            //}
        }


        private void BtnSalir_Click(object sender, RoutedEventArgs e)
        {
            // Dejo el UserControl vacío
            if (Window.GetWindow(this) is MainWindow ventana)
            {
                // Accede a un control público o propiedad de MainWindow
                ventana.AreaPrincipal.Content = null;
                ventana.Resetear_botones();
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



        private async void BtnAbrir_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog openFileDialog = new OpenFileDialog
            {
                InitialDirectory = RutaArchivos,
                Title = "Seleccionar el archivo de evento a mostrar",
                CheckFileExists = true,
                CheckPathExists = true,
                DefaultExt = "npz",
                Filter = "Numpy Array (*.npz)|*.npz",
                FilterIndex = 2,
                RestoreDirectory = true,
                ReadOnlyChecked = true,
                ShowReadOnly = true
            };
            if (openFileDialog.ShowDialog() == true)
            {
                Resetear_estado(); 
                TextBox_Archivo.Text = openFileDialog.FileName;
                RutaArchivos = System.IO.Path.GetDirectoryName(openFileDialog.FileName) ?? "";      // Si fuera nulo tomaria el valor vacío
                TextBlock_MensajeCargando.Visibility = Visibility.Visible;
                await Task.Delay(100);
                Grafico.Visibility = Visibility.Visible;
                try
                {
                    LeerArchivo(openFileDialog.FileName);
                    TextBlock_MensajeCargando.Visibility = Visibility.Hidden;
                }
                catch (Exception)
                {
                    MessageBox.Show("Error al leer el archivo, intentalo de nuevo...");
                    //throw;
                }
            }
        }



        public async void Abrir_Archivo_Desde_Fuera(string archivo)
        {
            // Se crea esta funcion para cuando se abre un archivo desde el formulario principal
            Resetear_estado();
            TextBox_Archivo.Text = archivo;
            RutaArchivos = System.IO.Path.GetDirectoryName(archivo) ?? "";      // Si fuera nulo tomaria el valor vacío
            TextBlock_MensajeCargando.Visibility = Visibility.Visible;
            await Task.Delay(100);
            Grafico.Visibility = Visibility.Visible;
            try
            {
                LeerArchivo(archivo);
                TextBlock_MensajeCargando.Visibility = Visibility.Hidden;
            }
            catch (Exception)
            {
                MessageBox.Show("Error al leer el archivo, intentalo de nuevo...");
                //throw;
            }
        }





        private void CheckBox_CheckedChange(object sender, RoutedEventArgs e)
        {
            // Se ha pulsado uno de los checkbox de un canal
            if (Grafico != null)
            {
                CheckBox chkbox = sender as CheckBox;
                string canal = (string)chkbox?.Content;

                // Anulo o no la posible selección de RMS
                string checkBoxRMS = "checkBoxRMS" + chkbox.Name.Substring(chkbox.Name.Length - 3, 3);
                CheckBox chkboxRMS = (CheckBox)this.FindName(checkBoxRMS);

                chkboxRMS.IsEnabled = (bool)chkbox.IsChecked;
                if (!(bool)chkbox.IsChecked)
                {
                    chkboxRMS.IsChecked = false;

                }

                List<ScottPlot.Plottables.SignalXY> listPlotCambiar = Grafico.Plot.PlottableList.OfType<ScottPlot.Plottables.SignalXY>().Where(x => x.LegendText == canal).ToList();

                if (listPlotCambiar.Count > 0)
                {
                    listPlotCambiar[0].IsVisible = (bool)chkbox.IsChecked;
                    Grafico.Refresh();
                }

            }

        }




        private void CheckBoxRMS_CheckedChange(object sender, RoutedEventArgs e)
        {
            // Se ha pulsado uno de los checkbox para seleccionar RMS en uno de los canales
            if (Grafico != null)
            {
                CheckBox chkbox = sender as CheckBox;
                // Compruebo que está habilitado para evitar la ejecución al desmarcar que esté visible
                string numero = chkbox.Name.Substring(chkbox.Name.Length - 1, 1);
                CheckBox chkboxNombre = (CheckBox)this.FindName("checkBoxCH" + numero);
                string canal = (string)chkboxNombre?.Content;
                int primerNumero = Int32.Parse(canal.FirstOrDefault(char.IsDigit).ToString());

                List<ScottPlot.Plottables.SignalXY> listPlotBorrar = Grafico.Plot.PlottableList.OfType<ScottPlot.Plottables.SignalXY>().Where(x => x.LegendText == canal).ToList();

                if (listPlotBorrar.Count > 0)
                {
                    // No deja camiar los datos de SignalXY. Es necesario crear uno nuevo y copiarle las caaracteristica
                    ScottPlot.Plottables.SignalXY plotMedida;

                    if ((bool)chkbox.IsChecked)
                    {
                        plotMedida = Grafico.Plot.Add.SignalXY(Medidas[0], MedidasRMS[primerNumero]);
                    }
                    else
                    {
                        plotMedida = Grafico.Plot.Add.SignalXY(Medidas[0], MedidasOriginales[primerNumero]);
                    }
                    plotMedida.Color = ColoresGraficas[primerNumero - 1];
                    plotMedida.LegendText = listPlotBorrar[0].LegendText;
                    plotMedida.LineWidth = listPlotBorrar[0].LineWidth;
                    plotMedida.Axes = listPlotBorrar[0].Axes;
                    plotMedida.LinePattern = listPlotBorrar[0].LinePattern;
                    plotMedida.LineColor = listPlotBorrar[0].LineColor;
                    Grafico.Plot.Remove(listPlotBorrar[0]);
                    Grafico.Refresh();
                }
                CheckBoxPuntos_CheckedChange(checkBoxPuntos, null);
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





        private void Actualizar_estado_checkbox()
        {
            // Visualiza o no el estado de los checkbox, de acuerdo a los canales
            TextBlock_RMS.Visibility = Visibility.Visible;
            if (configuracion.TipoMedida != null)
            {
                if (configuracion.TipoMedida.ToLower() == "continua") TextBlock_RMS.Visibility = Visibility.Hidden;
            }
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

            checkBoxRMSCH1.Visibility = Visibility.Hidden;
            checkBoxRMSCH2.Visibility = Visibility.Hidden;
            checkBoxRMSCH3.Visibility = Visibility.Hidden;
            checkBoxRMSCH4.Visibility = Visibility.Hidden;
            checkBoxRMSCH5.Visibility = Visibility.Hidden;
            checkBoxRMSCH6.Visibility = Visibility.Hidden;
            checkBoxRMSCH7.Visibility = Visibility.Hidden;
            checkBoxRMSCH8.Visibility = Visibility.Hidden;

            checkBoxEjes.Visibility = Visibility.Visible;											 
            checkBoxPuntos.Visibility = Visibility.Visible;
            checkBoxCoincideCero.Visibility = Visibility.Visible;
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

                if (configuracion.TipoMedida.ToLower() != "continua")
                {
                    nombrecheckbox = "checkBoxRMSCH" + i;
                    chkbox = (CheckBox)this.FindName(nombrecheckbox);
                    chkbox.Visibility = Visibility.Visible;
                    chkbox.IsChecked = false;
                }
                i++;
                if (i == 9) break;  // No se dará nunca, pero previene errores
            }
        }




        private void Resetear_estado()
        {
            // Limpiar los plots
            Grafico.Plot.Clear();
            
            // Resetar variables y controles por producirse quizá una nueva carga de archivo
            Medidas.Clear();
            TextBox_Archivo.Text = "";

            // Elimino los posibles marcados previos de visualizacion de RMS
            string nombrecheckbox;
            CheckBox chkbox;
            for (int i = 1; i <= 8; i++)
            {
                nombrecheckbox = "checkBoxRMSCH" + i;
                chkbox = (CheckBox)this.FindName(nombrecheckbox);
                chkbox.IsChecked = false;
            }

            Actualizar_estado_checkbox();       // Asi esconde todos de nuevo
        }






        public void LeerArchivo(string str_archivo)
        {
            // Desde la version 0.5 integro la configuración en el archivo NPZ


            // Empiezo a procesar los datos del archivo NPZ
            // Leer los datos desde el NPZ
            Medidas.Add(LoadNPZ(str_archivo, "arr_0.npy") ?? Array.Empty<double>());
            Medidas.Add(LoadNPZ(str_archivo, "arr_1.npy") ?? Array.Empty<double>());
            Medidas.Add(LoadNPZ(str_archivo, "arr_2.npy") ?? Array.Empty<double>());
            Medidas.Add(LoadNPZ(str_archivo, "arr_3.npy") ?? Array.Empty<double>());
            Medidas.Add(LoadNPZ(str_archivo, "arr_4.npy") ?? Array.Empty<double>());
            Medidas.Add(LoadNPZ(str_archivo, "arr_5.npy") ?? Array.Empty<double>());
            Medidas.Add(LoadNPZ(str_archivo, "arr_6.npy") ?? Array.Empty<double>());
            Medidas.Add(LoadNPZ(str_archivo, "arr_7.npy") ?? Array.Empty<double>());
            Medidas.Add(LoadNPZ(str_archivo, "arr_8.npy") ?? Array.Empty<double>());

            try
            {
                Leer_configuracion_desde_NPZ(str_archivo, "configuracion.npy");
            }
            catch
            {
                // Puede que sea un archivo antiguo y que por tanto no contine la configuración en el NPZ 
                // Se probará si existe el archivo *.info y si no pues se abrira con una configuración por defecto
                Abrir_configuracion_archivo_antguo(str_archivo);
            }

            Transformar_datos_instantaneos();
            CalcularMedidasRMS();
            Crear_graficos();
            Actualizar_estado_checkbox();

            if (configuracion.CanalesIntensidad.Count > 0)
            {
                bool HayCanalesTension = false;
                foreach (int canal in configuracion.Canales)
                {
                    if (configuracion.CanalesIntensidad.Contains(canal)) { continue; }
                    else
                    {
                        HayCanalesTension = true;
                        break;
                    }
                }
                if (HayCanalesTension)
                {
                    // Hay eje a derecha y a izquierda
                    checkBoxCoincideCero.Visibility = Visibility.Visible;
                    checkBoxCoincideCero.IsChecked = true;
                }
                else
                {
                    // Solo hay canales de intensidads a la izquierda
                    checkBoxCoincideCero.Visibility = Visibility.Hidden;
                    checkBoxCoincideCero.IsChecked = false;
                }
            }
            else
            {
                checkBoxCoincideCero.Visibility = Visibility.Hidden;
                checkBoxCoincideCero.IsChecked = false;
            }

            CheckBoxEjes_CheckedChange(checkBoxEjes, null);
            CheckBoxPuntos_CheckedChange(checkBoxPuntos, null);
            CheckBoxCoincideCero_CheckedChange(checkBoxCoincideCero, null);
            //checkBoxCoincideCero.IsChecked = true;
        }






        public static double[] LoadNPZ(string npz_file, string npy_file)
        {
            // En .NET (no pasa en .Framework) no lee correctamente en los NPZ y solo lee del orden de 3510 valores
            // Tanto en .NET como en .Framework lee correctamente los archivos NPY (contenidos en los NPZ)
            // Si creo un Stream del NPZ tampoco lee correctamente
            // Creo esta funcion para hacer la lectura de los NPY manualmente
            // Extrae el archivo npy y a continuacion lo lee
            string archivotemporal = System.IO.Path.GetDirectoryName(npz_file) + @"\" + npy_file;
            double[] resultado;
            using (ZipArchive zip = ZipFile.OpenRead(npz_file))
            {
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    if (entry.Name == npy_file)
                    {
                        if (System.IO.File.Exists(archivotemporal))
                        {
                            System.IO.File.Delete(archivotemporal);
                        }

                        entry.ExtractToFile(archivotemporal);
                        try
                        {
                            resultado = (double[])np.load(archivotemporal);
                        }
                        catch
                        {
                            // No se ha podido leer, quiere decir que está vacio
                            resultado = null;
                        }
                        System.IO.File.Delete(archivotemporal);
                        return resultado;
                    }
                }
            }
            return null;
        }





        public void Leer_configuracion_desde_NPZ(string npz_file, string npy_file)
        {
            // Lee la configuracion insertada en el archivo npz
            // Del archivo NPZ se trae una cadena compuesta por clave=valor (p.e.: "transformacionTensionReal= [1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0]; TiempoCapturaEventos= 1000"
            string cadena;
            NpzDictionary<byte[]> dict = np.Load_Npz<byte[]>(npz_file);
            NDArray datos_array = dict[npy_file];
            cadena = System.Text.Encoding.UTF8.GetString(datos_array.ToByteArray());
            configuracion.Cargar_valores_desde_cadena(cadena);
        }





        private void Abrir_configuracion_archivo_antguo(string str_archivo)
        {
            // Intento leer configuracion de un archivo antiguo (*.info)
            //// Primero intento mirar si existe el archivo con la información del evento ("archivo.info")
            string archivo_informacion = RutaArchivos + System.IO.Path.DirectorySeparatorChar + System.IO.Path.GetFileNameWithoutExtension(str_archivo) + ".info";
            List<string> lineas_info = new List<string>();


            if (System.IO.File.Exists(archivo_informacion))
            {
                // Existe la informacion del evento en el archivo
                lineas_info = System.IO.File.ReadAllLines(@"" + archivo_informacion).ToList();
                if ((lineas_info.Count >= 8) && ((lineas_info[0] == "EVENTO") || (lineas_info[0] == "CONTINUA")))
                {
                    String cadena;
                    String[] elementos;

                    configuracion.TipoMedida = lineas_info[0];
                    configuracion.Fecha_evento = lineas_info[1];

                    cadena = lineas_info[2];
                    configuracion.Canales.Clear();
                    cadena = cadena.Replace("[", "");
                    cadena = cadena.Replace("]", "");
                    elementos = cadena.Split(",", StringSplitOptions.RemoveEmptyEntries);
                    foreach (string Item in elementos)
                    {
                        configuracion.Canales.Add(int.Parse(Item));
                    }

                    cadena = lineas_info[3];
                    configuracion.CanalesDiferenciales.Clear();
                    String[] pares = cadena.Split("]", StringSplitOptions.RemoveEmptyEntries);
                    String temporal;
                    int[] par;
                    if (!((pares.Length == 1) && (pares[0] == "[")))
                    {
                        // Quiere decir que hay algún par
                        for (int i = 0; i < pares.Length; i++)
                        {
                            temporal = pares[i];
                            bool seguir = true;
                            while (seguir)
                            {
                                if (Char.IsNumber(temporal[0]))
                                {
                                    seguir = false;
                                    elementos = temporal.Split(",", StringSplitOptions.RemoveEmptyEntries);
                                    par = Array.ConvertAll(elementos, int.Parse);
                                    configuracion.CanalesDiferenciales.Add(par);
                                }
                                else
                                {
                                    //temporal = temporal.Replace(temporal[0].ToString(), "");
                                    temporal = temporal.Remove(0, 1);
                                }
                            }
                        }
                    }

                    cadena = lineas_info[4];
                    configuracion.CanalesIntensidad.Clear();
                    cadena = cadena.Replace("[", "");
                    cadena = cadena.Replace("]", "");
                    elementos = cadena.Split(",", StringSplitOptions.RemoveEmptyEntries);
                    foreach (string Item in elementos)
                    {
                        configuracion.CanalesIntensidad.Add(int.Parse(Item));
                    }

                    cadena = lineas_info[5];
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



                    cadena = lineas_info[6];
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

                    cadena = lineas_info[7];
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

                    configuracion.nanos_evento = double.Parse(lineas_info[8].Replace(".", ","));

                    // Hasta aqui el archivo de info en su version 0

                    if (lineas_info.Count >= 10)
                    {
                        // Para poder leer archivos antiguos
                        configuracion.TiempoCapturaEventos = int.Parse(lineas_info[9]);
                        configuracion.TiempoCapturaPostEventos = int.Parse(lineas_info[10]);
                    }
                }
            }
            else
            {
                // No existe el archivo *.info
                configuracion.Fecha_evento = "";
                configuracion.Canales.Clear();
                for (int i = 1; i < 9; i++)
                {
                    if (Medidas[i].Length > 0)
                    {
                        configuracion.Canales.Add(i);
                    }
                }
                configuracion.CanalesDiferenciales.Clear();
                configuracion.CanalesIntensidad.Clear();

                configuracion.transformacionTensionIntensidad.Clear();
                for (int i = 1; i < 9; i++)
                {
                    configuracion.transformacionTensionIntensidad.Add(1.0);
                }

                configuracion.transformacionTensionReal.Clear();
                for (int i = 1; i < 9; i++)
                {
                    configuracion.transformacionTensionReal.Add(1.0);
                }

                configuracion.nanos_evento = Convert.ToDouble(Medidas[0][0]);
                configuracion.TiempoCapturaEventos = 0;
                configuracion.TiempoCapturaPostEventos = 0;
            }
        }



        private void Crear_graficos()
        {
            // Empiezo a crear las series de datos (plots) en el gráfico
            // Dado que la libreria no permite diferenciar las leyendas, si hay intensidades se crean leyendas customizadas y separadas para las inrtensidades y los voltajes.
            String texto;
            bool HayCanalesIntensidad;
            bool HayCanalesTension;
            ScottPlot.Plottables.SignalXY plotMedida;
            ScottPlot.Legend leyendaIZQ = new(Grafico.Plot);
            ScottPlot.Legend leyendaDCHA = new(Grafico.Plot);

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
                Grafico.Plot.Axes.Right.Label.Text = "";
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

            // Si tengo información del evento pinto un eje vertical en el 0 que es el momento
            ScottPlot.Plottables.VerticalLine plotlineaVertical = Grafico.Plot.Add.VerticalLine(0);
            plotlineaVertical.LineColor = ScottPlot.Colors.Grey;
            if ((configuracion.TipoMedida.ToLower() == "eventos") || (configuracion.TipoMedida.ToLower() == "evento"))
            {
                Grafico.Plot.Title($"Mediciones durante evento de fecha: {configuracion.Fecha_evento}   ({configuracion.TiempoCapturaEventos / 1000000:F3} seg. antes y {configuracion.TiempoCapturaPostEventos / 1000000:F3} seg. despues)");
            }
            else Grafico.Plot.Title($"Mediciones durante medida continua de fecha: {configuracion.Fecha_evento}");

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
            Grafico.Plot.Axes.Link(Grafico, x:true, y: true);
            Grafico.Plot.Axes.Title.FullFigureCenter = true;
            Grafico.Plot.Axes.AutoScale();
            Grafico.Refresh();
        }






        private void Transformar_datos_instantaneos()
        {
            // Es la función que desde los datos de la cola, transforma los datos:
            // Ajusta los tiempos, modificando los tiempos y referenciandolos al valor recibido como Origen.
            // Los deja como Microsegundos con precision de nanosegundos
            // Deja los datos diferenciales en su primer canal
            // Transformando los valores a su valor real(los transforma) dependiendo de las constantes de transformación

            // Ajusto los tiempos que vienen en nanosegundos a la referencia del evento. Queda como Segundos con precision de microsegundos
            for (int i = 0; i < Medidas[0].Length; i++)
            {
                Medidas[0][i] = Math.Round((Medidas[0][i] - configuracion.nanos_evento) / 1000000000, 6);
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



        //public void CalcularMedidasRMS()
        //{
        //     =========== METODO 1 ===========
        //     FUNCIONA CORRECTAMENTE
        //     CREA UNA VENTANA DESLIZANTE DE UN DETERMINADO NÚMERO DE MUESTRAS.CALCULA EL RMS DE LOS DATOS DE LA VENTANA Y EL VALOR RMS LO ALMACENA EN LA POSICIÓN DEL LADO DERECHO DE LA VENTANA
        //     LOS DATOS AL PRINCIPIO(CUANDO TODAVÍA NO HAY VENTANA SUFICIENTE) SE RELLENAN CON EL PRIMER VALOR
        //     PROBLEMAS: AL TOMAR UN NUMERO FIJO DE DATOS PARA LOS CÁLCULOS, PUEDE QUE ESE NUMERO NO COINCIDA CON UN PERIODO EXACTO Y ESO
        //     OCASIONA QUE SE PRODUZCA CIERTO RIZADO EN LOS DATOS OBTENIDOS
        //                 // Mas o menos 10 ciclos > con oversamplig = 1 el muestreo es cada 30 micros. 666 muestras por ciclo
        //                 //int ventana = 650;           // Mas o menos 10 ciclos > con oversamplig = 64 el muestreo es cada 300 micros. 66 muestras por ciclo
        //     double microsmuestreo = 1000000 * (((Medidas[0][1] - Medidas[0][0]) + (Medidas[0][Medidas[0].Length - 1] - Medidas[0][Medidas[0].Length - 2])) / 2);
        //    int ventana = Convert.ToInt32(TIEMPO_CALCULO_RMS_MSEG * 1000 / microsmuestreo);
        //    double[] datosiniciales;

        //    // La ventana no puede ser mayor que los datos
        //    if (ventana > Medidas[0].Length)
        //        ventana = Medidas[0].Length;

        //    MedidasOriginales = Medidas.ToList();
        //    MedidasRMS = Medidas.ToList();

        //    foreach (int canal in configuracion.Canales)
        //    {
        //        datosiniciales = Medidas[canal];

        //        if (datosiniciales == null || datosiniciales.Length < ventana)
        //            throw new ArgumentException("Las medidas debe tener al menos el tamaño de la ventana para el calculo de RMS.");

        //        List<double> resultado = new List<double>();

        //        for (int i = 0; i <= datosiniciales.Length - ventana; i++)
        //        {
        //            double sumaCuadrados = 0;
        //            for (int j = 0; j < ventana; j++)
        //            {
        //                sumaCuadrados += datosiniciales[i + j] * datosiniciales[i + j];
        //            }

        //            double promedio = sumaCuadrados / ventana;
        //            if (i == 0)
        //            {
        //                // Relleno los datos iniciales del tamaño de la ventana. El resto ya seran los valores obtenidos. Relleno con el primer valor
        //                for (int j = 0; j < ventana - 1; j++)
        //                {
        //                    resultado.Add(Math.Sqrt(promedio));
        //                }
        //            }
        //            resultado.Add(Math.Sqrt(promedio));
        //        }

        //        MedidasRMS[canal] = resultado.ToArray();
        //    }
        //}



        public void CalcularMedidasRMS(int nPeriodos = CICLOS_CALCULO_RMS, int nPuntosBorde = NUMERO_PUNTOS_CALCULO_MEDIDAS_EN_BORDES)
        {
            //     =========== METODO 2 ===========
            //     FUNCIONA CORRECTAMENTE
            //     CREA UNA VENTANA DESLIZANTE DE UN DETERMINADO NÚMERO DE MUESTRAS. EL NUMERO DE MUESTRAS SE CALCULA PARA COGER N PERIODOS ENTEROS
            //     AL PINCIPIO Y AL FINAL EL NUMERO DE MUESTRAS ES PARA CONTENER UN NUMERO MINIMO DE CICLOS (MENOR QUE PARA EL CALCULO NORMAL)
            //     CALCULA EL RMS DE LOS DATOS DE LA VENTANA Y EL VALOR RMS LO ALMACENA EN LA POSICIÓN DEL CENTRO DE LA VENTANA
            //     LOS DATOS AL PRINCIPIO (CUANDO TODAVÍA NO HAY VENTANA SUFICIENTE) SE RELLENAN CON LA MEDIA DE X VALORES RMS BUENOS
            //     LOS DATOS AL FINAL (CUANDO YA NO HAY VENTANA SUFICIENTE) SE RELLENAN CON LA MEDIA DE X VALORES RMS BUENOS
            //     SE HA INTRODUCIDO LA MEJORA DE NO RESTAR LA MEDIA DE LA SEÑAL EN EL CALCULO DEL RMS.
            //     POR TANTO, CALCULA EL RMS DE LA SEÑAL COMPLETA. SI TIENE COMPONENTE DE CONTINUA, SE INCLUIRA EN EL RMS (MUCHO MEJOR PARA SEÑALES CONTINUAS O CON ESTE COMPONENTE) 
            //     PROBLEMAS: UN POCO ENREVESADO. MAL FUNCIONAMIENTO SI SE MODIFICA LA FRECUENCIA (PROBLEMAS PARA CALCULAR LA FRECUENCIA)

            // Se construye un array creciente con la integral (creciente) de los cuadrados.
            // Para calcular en valor en un punto, se hace la resta en la integral en un punto menos la integral en otro punto [integran definida]
            // nPeriodos son los periodos que utiliza en cada punto para calcular el valor RMS
            // nPuntosBorde es los puntos que utiliza al principio y al final (de los datos bien calculados porque hay margen) para calcular la media y rellenar el principio y el final
            double[] datosiniciales;

            if (Medidas[0].Length == 0)
                throw new ArgumentException("Los arrays de tiempos y valores no permiten calcular los valores RMS.");

            MedidasOriginales = Medidas.ToList();
            MedidasRMS = Medidas.ToList();

            foreach (int canal in configuracion.Canales)
            {
                // Paso a rellenar los valores RMS de cada canal
                datosiniciales = Medidas[canal];

                if (datosiniciales == null)
                    throw new ArgumentException("Las medidas debe tener al menos el tamaño de la ventana para el calculo de RMS.");

                int n = Medidas[canal].Length;
                double[] resultado = new double[n];

                if (n == 1)
                {
                    // Solo hay un valor. No hay que hacer casi nada
                    resultado[0] = Math.Abs(datosiniciales[0]);
                    MedidasRMS[canal] = resultado.ToArray();
                    continue;
                }

                //// Calculo el valor medio de la señal
                //double suma = 0.0;
                //for (int k = 0; k < n; k++)
                //    suma += datosiniciales[k];
                //double mediaX = suma / n;

                // Estimar frecuencia de la señal. Necesito la frecuencia para constituir la ventana como numero completo de ciclos, de lo contrario se introducen armonicos
                double frecuencia = EstimarFrecuenciaCanal(canal);
                if (frecuencia <= 0.0 || double.IsNaN(frecuencia) || double.IsInfinity(frecuencia))
                    frecuencia = FRECUENCIA_DEFECTO;

                double seg_MitadVentana = (nPeriodos / frecuencia) * 0.5;
                //double seg_duracionMinima = CICLOS_MINIMOS_CALCULO_RMS / frecuencia;
                double seg_duracionMinima = Math.Min(CICLOS_MINIMOS_CALCULO_RMS / frecuencia, nPeriodos / frecuencia);      // Esta segunda opcion para evitar una mala configuracion (minimo mayor que numero periodos normales)


                // Integral acumulada por trapecios de (x - mediaX)^2
                double[] integral = new double[n];
                integral[0] = 0.0;

                double Valor_Previo_Medido = datosiniciales[0];
                double Valor_Previo_Medido_Cuadrado = Valor_Previo_Medido * Valor_Previo_Medido;
                double suma_cuadrados = Valor_Previo_Medido_Cuadrado;

                // Construyo el array de la integral (area a base de los trapecios cuya base es dt y la altura es la medida al cuadrado)
                // En cada punto se almacena el area de la curva desde el origen hasta ese punto
                for (int i = 1; i < n; i++)
                {
                    double Valor_Actual_Medido = datosiniciales[i];
                    double Valor_Actual_Medido_Cuadrado = Valor_Actual_Medido * Valor_Actual_Medido;
                    double dt = Medidas[0][i] - Medidas[0][i - 1];

                    integral[i] = integral[i - 1] + 0.5 * (Valor_Previo_Medido_Cuadrado + Valor_Actual_Medido_Cuadrado) * dt;
                    suma_cuadrados += Valor_Actual_Medido_Cuadrado;
                    Valor_Previo_Medido_Cuadrado = Valor_Actual_Medido_Cuadrado;
                }

                double tMin = Medidas[0][0];
                double tMax = Medidas[0][n - 1];
                double integralMin = integral[0];
                double integralMax = integral[n - 1];

                // Ventana deslizante centrada con punteros monotónicos
                int ptrIni = 0;
                int ptrFin = 0;

                int primerValido = -1;
                int ultimoValido = -1;
                int totalValidos = 0;

                for (int i = 0; i < n; i++)
                {


                    // Opcion inicial que hace que al principio o al final pueda tomar como válida cuando solamente tiene datos en la semiventana (derecha por ejemplo al principio)
                    //double AnchoVentana = Math.Min(tFinVentana, tMax) - Math.Max(tIniVentana, tMin);            // Ancho de la ventana (se hace asi porque al principio y final sera mas pequeña)

                    // Opcion mejorada para que el ancho de la ventana sea siempre como mínimo tanto a la derecha como a la izquierda, aunque sea no del ancho estandar de nPeriodos
                    // sino solamente del ancho mínimo configurado en la aplicación
                    // Lo hago asi porque si solo tomo puede coger la ventana a la derecha, se crean armonicos
                    double AnchoVentana = CalcularAnchoVentana(Medidas[0][i], tMin, tMax, seg_MitadVentana, seg_duracionMinima);
                    double tCurr = Medidas[0][i];
                    double tIniVentana = tCurr - AnchoVentana * 0.5;
                    double tFinVentana = tCurr + AnchoVentana * 0.5;

                    if (AnchoVentana >= seg_duracionMinima)
                    {
                        // La ventana es suficientemente ancha para calcular el valor RMS. Interpolo en valor de la integrales por si los tiempos inicial d ela ventana coincide entre dos puntos de la muestra
                        double valorIntegralInicial = InterpolarCreciente(tIniVentana, Medidas[0], integral, integralMin, integralMax, ref ptrIni);
                        double valorIntegralFinal = InterpolarCreciente(tFinVentana, Medidas[0], integral, integralMin, integralMax, ref ptrFin);

                        double IntegralVentana = valorIntegralFinal - valorIntegralInicial;
                        if (IntegralVentana < 0.0) IntegralVentana = 0.0;

                        resultado[i] = Math.Sqrt(IntegralVentana / AnchoVentana);
                        if (primerValido == -1) primerValido = i;
                        ultimoValido = i;
                        totalValidos++;
                    }
                }

                // Caso extremo: señal demasiado corta para alcanzar duracionMinima
                if (totalValidos == 0)
                {
                    double duracionTotal = tMax - tMin;
                    double rmsCorto;
                    if (duracionTotal > 1e-15 && integralMax > 0.0)
                    {
                        rmsCorto = Math.Sqrt(integralMax / duracionTotal);
                    }
                    else
                    {
                        rmsCorto = Math.Sqrt(suma_cuadrados / n);
                    }

                    Array.Fill(resultado, rmsCorto);
                    MedidasRMS[canal] = resultado;
                    continue;

                }

                // Relleno inicial: media de los primeros nPuntosBorde valores válidos
                int mIni = Math.Min(nPuntosBorde, totalValidos);
                double sumaInicio = 0.0;
                int encontradosIni = 0;
                for (int i = primerValido; i <= ultimoValido && encontradosIni < mIni; i++)
                {
                    if (duracionValida(Medidas[0][i], tMin, tMax, seg_MitadVentana, seg_duracionMinima))
                    {
                        sumaInicio += resultado[i];
                        encontradosIni++;
                    }
                }
                if (primerValido > 0 && encontradosIni > 0)
                    Array.Fill(resultado, sumaInicio / encontradosIni, 0, primerValido);

                // Relleno final: media de los últimos nPuntosBorde valores válidos
                int mFin = Math.Min(nPuntosBorde, totalValidos);
                double sumaFin = 0.0;
                int encontradosFin = 0;
                for (int i = ultimoValido; i >= primerValido && encontradosFin < mFin; i--)
                {
                    if (duracionValida(Medidas[0][i], tMin, tMax, seg_MitadVentana, seg_duracionMinima))
                    {
                        sumaFin += resultado[i];
                        encontradosFin++;
                    }
                }
                if (ultimoValido < n - 1 && encontradosFin > 0)
                    Array.Fill(resultado, sumaFin / encontradosFin, ultimoValido + 1, n - (ultimoValido + 1));

                MedidasRMS[canal] = resultado.ToArray();
            }
        }


        private static bool duracionValida(double tCurr, double tMin, double tMax, double halfT, double duracionMinima)
        {
            // Devolvera cierto si para un determinado tiempo, tiene tiempo suficiente a la derecha y a la izquierda para constituir una ventana
            // Esa ventana será valida tanto con una duración de acuerdo al numero de periodos establecidos para el cáclculo de RMS como con la duracion minima para calcular el RMS
            return (((Math.Min(tCurr + halfT, tMax) - Math.Max(tCurr - halfT, tMin)) >= duracionMinima) &&
                    ((tCurr - duracionMinima * 0.5) >= tMin) &&
                    ((tCurr + duracionMinima * 0.5) <= tMax));
        }



        private static double CalcularAnchoVentana(double tCurr, double tMin, double tMax, double halfT, double duracionMinima)
        {
            // Devolvera el ancho de la ventana para un determinado tiempo, tiene tiempo suficiente a la derecha y a la izquierda para constituir una ventana
            // Esa ventana será valida tanto con una duración de acuerdo al numero de periodos establecidos para el cálculo de RMS como con la duracion minima para calcular el RMS
            if (duracionValida(tCurr, tMin, tMax, halfT, duracionMinima))
            {
                // Como la ventana es valida puede tener un ancho desde minimo hasta la longitud establecida por numero de periodos
                double duracionSemiVentana = Math.Min((tCurr - tMin), (tMax - tCurr));
                if (duracionSemiVentana < halfT)
                {
                    // Se esta aplicando ventana minima (no llega a la ventana deseada)
                    //return duracionSemiVentana * 2.0;                         // Haciendolo asi coge en ocasiones partes de un ciclo y genera oscilaciones en el valor obtenido
                    return duracionMinima;
                }
                else return halfT * 2.0;
            }
            else return 0.0;
        }



        private static double InterpolarCreciente(double xVal, double[] Valores_X, double[] Valores_Y, double leftVal_Y, double rightVal_Y, ref int idx)
        {
            // En un dos array con valores de x e y (x creciente - en este caso los tiempos-), interpola para obtener el valor y de una determinada x que puede quedar entre dos valores x del array
            // Se pasa con referencia el puntero de la posición actual para, al ser forzosamente creciente, no perder tiempo recorriendo el array buscando los valores x para los que calcular
            if (xVal <= Valores_X[0]) return leftVal_Y;
            if (xVal >= Valores_X[^1]) return rightVal_Y;

            while (idx < Valores_X.Length - 2 && Valores_X[idx + 1] < xVal)
                idx++;

            // Por si por error no hubiera valorews crecientes. En nuestro caso nunca se producieria
            while (idx > 0 && Valores_X[idx] > xVal)
                idx--;

            double x0 = Valores_X[idx];
            double x1 = Valores_X[idx + 1];
            double intervalo_X = x1 - x0;
            if (Math.Abs(intervalo_X) < 1e-15)
                return Valores_Y[idx];

            return Valores_Y[idx] + ((xVal - x0) / intervalo_X) * (Valores_Y[idx + 1] - Valores_Y[idx]);
        }



        //public double EstimarFrecuenciaCanal(int canal, double? media_señal = null)
        //{
        //    // METODO 1
        //    // CALCULA LA FRECUENCIA CONSIDERANDO QUE LA SEÑAL EXISTE EN TODO EL RANGO
        //    // PUEDE CONTENER ERRORE GRAVES SI LA SEÑAL CAE A CERO EN ALGUN TRAMO O TIENE RUIDO Y SE PRODUCEN MUCHOS CRUCES DE CERO
        //    // Calculo de la frecuencia estimada de un determinado canal.
        //    // Se utilizará para varios fines y sobre todo para calcular el valor RMS.
        //    // Para calcularlo se detectan los cruces por cero e la señal (quitando la media)
        //    // Si no se especifica la media de la señal, se calcula en esta funcion

        //    double[] valores = Medidas[canal].ToArray();
        //    double[] tiempos = Medidas[0];
        //    int num_medidas = 0;
        //    double media = 0;
        //    const double frecuencia_defecto = 0.0;

        //    if (tiempos is null || valores is null || tiempos.Length < 2 || tiempos.Length != valores.Length)
        //        return frecuencia_defecto;

        //    num_medidas = valores.Length;


        //    // Quito la media de las medidas (por si tuviera componente de continua)
        //    if (media_señal.HasValue)
        //    {
        //        // Me han pasado la media como valor de entrada
        //        media = media_señal.Value;
        //    }
        //    else
        //    {

        //        double suma = 0.0;
        //        for (int k = 0; k < num_medidas; k++)
        //            suma += valores[k];
        //        media = suma / num_medidas;
        //    }
        //    for (int k = 0; k < num_medidas; k++)
        //    {
        //        valores[k] -= media;
        //    }


        //    // Cruces por cero ascendentes: (x[:-1] < 0) & (x[1:] >= 0)
        //    // y tiempos interpolados tc
        //    double primerCruce = 0.0;
        //    double ultimoCruce = 0.0;
        //    int numCruces = 0;

        //    double xPrev = valores[0];
        //    double tPrev = tiempos[0];

        //    for (int k = 0; k < num_medidas - 1; k++)
        //    {
        //        double tCurr = tiempos[k + 1];
        //        double xCurr = valores[k + 1];

        //        if (xPrev < 0.0 && xCurr >= 0.0)
        //        {
        //            double dx = xCurr - xPrev;
        //            double tc = Math.Abs(dx) > 1e-15
        //                ? tPrev - xPrev * (tCurr - tPrev) / dx
        //                : tPrev;

        //            if (numCruces == 0)
        //                primerCruce = tc;

        //            ultimoCruce = tc;
        //            numCruces++;
        //        }

        //        xPrev = xCurr;
        //        tPrev = tCurr;
        //    }

        //    // Si no hay suficientes cruces no se puede determinar la frecuencia
        //    double duracion = ultimoCruce - primerCruce;
        //    if ((numCruces < 2) || (duracion <= 0.0))
        //        return frecuencia_defecto;

        //    return (numCruces - 1) / duracion;
        //}





        //public double EstimarFrecuenciaCanal(int canal, double? media_señal = null)
        //{
        //    // METODO 2
        //    // CALCULA LA FRECUENCIA DESCARTANDO LOS CRUCES QUE PUDIERAN SER POR RUIDO (CONSIDERA QUE SE CRUZA EL CERO CUANDO A UN LADO O A OTRO SE SUPERA EL UMBRAL)
        //    // PUEDE CONTENER ERRORES GRAVES SI LA SEÑAL CAE A CERO EN ALGUN TRAMO
        //    // Calculo de la frecuencia estimada de un determinado canal.
        //    // Se utilizará para varios fines y sobre todo para calcular el valor RMS.
        //    // Para calcularlo se detectan los cruces por cero e la señal (quitando la media)
        //    // Si no se especifica la media de la señal, se calcula en esta funcion

        //    double[] valores = Medidas[canal];
        //    double[] tiempos = Medidas[0];
        //    double media = 0;


        //    if (tiempos is null || valores is null || tiempos.Length < 2 || tiempos.Length != valores.Length)
        //        return FRECUENCIA_DEFECTO;

        //    int num_medidas = valores.Length;


        //    // Quito la media de las medidas (por si tuviera componente de continua)
        //    if (media_señal.HasValue)
        //    {
        //        // Me han pasado la media como valor de entrada
        //        media = media_señal.Value;
        //    }
        //    else
        //    {
        //        double suma = 0.0;
        //        for (int k = 0; k < num_medidas; k++)
        //            suma += valores[k];
        //        media = suma / num_medidas;
        //    }

        //    // Calcular amplitud máxima centrada para fijar un umbral relativo de actividad
        //    double maxAbs = 0.0;
        //    for (int k = 0; k < num_medidas; k++)
        //    {
        //        double absVal = Math.Abs(valores[k] - media);
        //        if (absVal > maxAbs)
        //            maxAbs = absVal;
        //    }

        //    // Si la señal es prácticamente nula/plana, no hay frecuencia fiable
        //    if (maxAbs < 1e-9)
        //        return FRECUENCIA_DEFECTO;

        //    // Umbral de actividad
        //    double umbral = maxAbs * 0.15;

        //    // Resto la media a los valores
        //    for (int k = 0; k < num_medidas; k++)
        //    {
        //        valores[k] -= media;
        //    }


        //    // Cruces por cero ascendentes: (x[:-1] < 0) & (x[1:] >= 0)
        //    // y tiempos interpolados tc
        //    double primerCruce = 0.0;
        //    double ultimoCruce = 0.0;
        //    int numCruces = 0;

        //    double xPrev = valores[0];
        //    double tPrev = tiempos[0];

        //    for (int k = 0; k < num_medidas - 1; k++)
        //    {
        //        double tCurr = tiempos[k + 1];
        //        double xCurr = valores[k + 1];

        //        bool tramoActivo = Math.Abs(xPrev) > umbral || Math.Abs(xCurr) > umbral;

        //        if (tramoActivo && xPrev < 0.0 && xCurr >= 0.0)
        //        {
        //            double dx = xCurr - xPrev;
        //            double tc = Math.Abs(dx) > 1e-15
        //                ? tPrev - xPrev * (tCurr - tPrev) / dx
        //                : tPrev;

        //            if (numCruces == 0)
        //                primerCruce = tc;

        //            ultimoCruce = tc;
        //            numCruces++;
        //        }

        //        xPrev = xCurr;
        //        tPrev = tCurr;
        //    }

        //    double duracion = ultimoCruce - primerCruce;

        //    // Si no hay suficientes cruces no se puede determinar la frecuencia
        //    if ((numCruces < 2) || (duracion <= 0.0))
        //        return FRECUENCIA_DEFECTO;

        //    return (numCruces - 1) / duracion;
        //}


        public double EstimarFrecuenciaCanal(int canal, double? media_señal = null)
        {
            // METODO 3
            // CALCULA LA FRECUENCIA CONSIDERANDO QUE LA SEÑAL PUEDE NO EXISTIR EN TODO EL RANGO (PUEDE HABER CAIDO A CERO), MIRA LOS CRUCES SOLAMENTE EN TRAMOS O TROZOS DONDE LA
            // SEÑAL SUPERA LOS UMBRALES (ESTA ACTIVA).
            // Calculo de la frecuencia estimada de un determinado canal.
            // Se utilizará para varios fines y sobre todo para calcular el valor RMS.
            // Para calcularlo se detectan los cruces por cero e la señal (quitando la media)
            // Si no se especifica la media de la señal, se calcula en esta funcion

            double[] valores = Medidas[canal];
            double[] tiempos = Medidas[0];

            if (tiempos is null || valores is null || tiempos.Length < 2 || tiempos.Length != valores.Length)
                return FRECUENCIA_DEFECTO;

            int num_medidas = valores.Length;
            double media;

            // Calculo la media si no la recibo como parametro
            if (media_señal.HasValue)
            {
                media = media_señal.Value;
            }
            else
            {
                double suma = 0.0;
                for (int k = 0; k < num_medidas; k++)
                    suma += valores[k];
                media = suma / num_medidas;
            }

            // Calculo la amplitud máxima centrada para fijar el umbral de actividad
            double maxAbs = 0.0;
            for (int k = 0; k < num_medidas; k++)
            {
                double absVal = Math.Abs(valores[k] - media);
                if (absVal > maxAbs)
                    maxAbs = absVal;
            }

            if (maxAbs < 1e-9)
                return FRECUENCIA_DEFECTO;

            double umbral = maxAbs * COEFICIENTE_UMBRAL_RESPECTO_MAXIMO;

            // Buscar el tramo activo contiguo más largo (por duración temporal)
            int mejorInicio = -1;
            int mejorFin = -1;
            double mejorDuracion = 0.0;
            int tramoInicio = -1;
            int ultimoIndiceActivo = -1;
            double ultimoTiempoActivo = 0.0;

            for (int k = 0; k < num_medidas; k++)
            {
                double tCurr = tiempos[k];
                bool superaUmbral = Math.Abs(valores[k] - media) > umbral;

                if (superaUmbral)
                {
                    // Se ha superado el umbral por tanto tomo este punto como inicio de un posible tramo con señal para medir la frecuencia
                    if (tramoInicio == -1)
                        tramoInicio = k;

                    ultimoIndiceActivo = k;
                    ultimoTiempoActivo = tCurr;
                }
                else if (tramoInicio != -1 && (tCurr - ultimoTiempoActivo) > TIEMPO_DEBE_CAER_SEÑAL_PARA_COMSIDERAR_HA_CAIDO)
                {
                    // Se ha caido la señal durante un tiempo superior al umbral y se mirando el final del tramo con señal
                    double dur = ultimoTiempoActivo - tiempos[tramoInicio];
                    if (dur > mejorDuracion)
                    {
                        mejorDuracion = dur;
                        mejorInicio = tramoInicio;
                        mejorFin = ultimoIndiceActivo;
                    }

                    // Preparo las variables para volver a pillar tramos con señal que superen el umbral
                    tramoInicio = -1;
                    ultimoIndiceActivo = -1;
                }
            }

            if (tramoInicio != -1 && ultimoIndiceActivo > tramoInicio)
            {
                double dur = ultimoTiempoActivo - tiempos[tramoInicio];
                if (dur > mejorDuracion)
                {
                    mejorDuracion = dur;
                    mejorInicio = tramoInicio;
                    mejorFin = ultimoIndiceActivo;
                }
            }

            if (mejorInicio < 0 || mejorFin <= mejorInicio || mejorDuracion < DURACION_MINIMA_TRAMO_PARA_CALCULO_FRECUENCIA)
                return FRECUENCIA_DEFECTO;

            // Se ha acabado de mirar los posibles tramos con señal, escogiendo el mejor tramo, donde la señal esta activa.
            // Se pasa a mirar los cruces en ese tramo elegido
            // Calcular cruces por cero ascendentes interpolados solo dentro del tramo elegido
            double primerCruce = 0.0;
            double ultimoCruce = 0.0;
            int numCruces = 0;

            double xPrev = valores[mejorInicio] - media;
            double tPrev = tiempos[mejorInicio];

            for (int k = mejorInicio + 1; k <= mejorFin; k++)
            {
                double tCurr = tiempos[k];
                double xCurr = valores[k] - media;

                if (xPrev < 0.0 && xCurr >= 0.0)
                {
                    double dx = xCurr - xPrev;
                    double tc = Math.Abs(dx) > 1e-15
                        ? tPrev - xPrev * (tCurr - tPrev) / dx
                        : tPrev;

                    if (numCruces == 0)
                        primerCruce = tc;

                    ultimoCruce = tc;
                    numCruces++;
                }

                xPrev = xCurr;
                tPrev = tCurr;
            }

            double duracion = ultimoCruce - primerCruce;

            // Si no hay suficientes cruces no se puede determinar la frecuencia
            if ((numCruces < 2) || (duracion <= 0.0))
                return FRECUENCIA_DEFECTO;

            return (numCruces - 1) / duracion;
        }

    }
}