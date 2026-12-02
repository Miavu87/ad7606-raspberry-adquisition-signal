// Copyright (C) 2026 JMCC
// SPDX-License-Identifier: GPL-3.0-or-later

#pragma warning disable CA1416
#pragma warning disable IDE0090
#pragma warning disable IDE0044
#pragma warning disable IDE0028


using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using iio;
using MsBox.Avalonia;
using MsBox.Avalonia.Enums;
using SharpConfig;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection.Metadata.Ecma335;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Configuration = SharpConfig.Configuration;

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
        public string? archivo_configuracion { get; private set; }                   // Para poder leerlo desde fuera
        private string RutaArchivosConfiguracion = "";


        public WindowConfiguracion(ConfiguracionMedidas conf, String archivo_configuracion)
        {
            // Puedo recibir la configuracion (si ya es la segunda vez que se viene por aqui)
            // Se recibirá el archivo de configuración si se vuelve aqui habiendolo establecido para proponer guardarlo en el mismo sitio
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
            }


            // A los campos que son ComboBox les asigno las opciones de posible eleccion
            //CancellationTokenSource? _cts;
            //Task? Procesocomprobardispositivo;
            //_cts = new CancellationTokenSource();
            //Procesocomprobardispositivo = Task.Run(() => Procesocomprobardispositivo_DoWork(_cts.Token));

            var ComboBox = this.FindControl<ComboBox>("TextBox_uri");
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                var mainWin = desktop.MainWindow as MainWindow;
                if (mainWin != null)
                {
                    ComboBox.ItemsSource = mainWin.Dispositivos;
                }
            }


            ComboBox = this.FindControl<ComboBox>("TextBox_tipo_placa");
            ComboBox.ItemsSource = new List<string>
            {
                "Versión 1",
                "Versión 5",
                "Versión 106"
            };


            ComboBox = this.FindControl<ComboBox>("TextBox_tipo_medida");
            ComboBox.ItemsSource = new List<string>
            {
                "Eventos",
                "Continua"
            };

            ComboBox = this.FindControl<ComboBox>("TextBox_ComprimirCapturas");
            ComboBox.ItemsSource = new List<string>
            {
                "True",
                "False"
            };

            ComboBox = this.FindControl<ComboBox>("TextBox_Oversampling");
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

            ComboBox = this.FindControl<ComboBox>("TextBox_GrabarEstadoCanales");
            ComboBox.ItemsSource = new List<string>
            {
                "True",
                "False"
            };

            ComboBox = this.FindControl<ComboBox>("TextBox_GrabarVariaciones");
            ComboBox.ItemsSource = new List<string>
            {
                "True",
                "False"
            };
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
                Dispatcher.UIThread.Invoke(new Action(() => {
                    var ComboBox = this.FindControl<ComboBox>("TextBox_uri");
                    ComboBox.ItemsSource = Opcions_uri;
                }));
            }
            catch (Exception ex)
            {
                Console.WriteLine("Dispositivo no encontrado. No se puede rellenar el combobox");
            }
        }






        private async void Abrir_Archivo_Click(object sender, RoutedEventArgs e)
        {
            // Se solicita abrir un archivo *.ini
            if (!string.IsNullOrWhiteSpace(TextBox_Archivo.Text))
            {
                RutaArchivosConfiguracion = Path.GetDirectoryName(TextBox_Archivo.Text);
            }
            else
            {
                RutaArchivosConfiguracion = Directory.GetCurrentDirectory() + Path.DirectorySeparatorChar + "conf";
            }

            var filter = new FilePickerFileType[]
            {
            new("Archivos de configuración (*.ini)")
            {
                Patterns = ["*.ini"],
            },
            };

            var carpetaInicio = await StorageProvider.TryGetFolderFromPathAsync(RutaArchivosConfiguracion);

            // Iniciar operacion asincrona para abrir el dialogo.
            var archivos = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Seleccionar el archivo de configuración",
                AllowMultiple = false,
                SuggestedStartLocation = carpetaInicio,
                FileTypeFilter = filter,
            });

            if (archivos.Count >= 1)
            {
                TextBox_Archivo.Text = archivos[0].Path.LocalPath;
                RutaArchivosConfiguracion = System.IO.Path.GetDirectoryName(archivos[0].Path.LocalPath) ?? "";      // Si fuera nulo tomaria el valor vacío

                MiConfiguracion = Configuration.LoadFromFile(TextBox_Archivo.Text);
                Actualizar_Controles_Con_Ini();

                string resultado = await Analizar_validez_datos_introducidos();
                if (resultado == "")
                {
                    // No ha habido errores al analizar los datos introducidos. Los paso a configuración
                    if (Pasar_campos_a_configuracion())
                        configuracion_original.CopiarDesde(configuracion);
                }
                else
                {
                    // Los datos del archivo no son convertibles a la variable. Errores
                    await MessageBoxManager.GetMessageBoxStandard("ERROR", $"HAY ERRORES EN LOS DATOS DEL ARCHIVO. \nError en el campo: {resultado}.", ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowWindowDialogAsync(this);
                }
            }
        }




        private async void Guardar_Archivo_Click(object sender, RoutedEventArgs e)
        {
            // Se guardará un archivo ini

            string resultado = await Analizar_validez_datos_introducidos();
            if (resultado == "") 
            {
                // No ha habido errores al analizar los datos introducidos. Los paso a configuración
                if (Pasar_campos_a_configuracion())
                {
                    // No ha habido errores al trasladar todo a la variable configuracion
                    if (!string.IsNullOrWhiteSpace(TextBox_Archivo.Text))
                    {
                        RutaArchivosConfiguracion = Path.GetDirectoryName(TextBox_Archivo.Text);
                    }
                    else
                    {
                        RutaArchivosConfiguracion = Directory.GetCurrentDirectory() + Path.DirectorySeparatorChar + "conf";
                    }

                    var carpetaInicio = await StorageProvider.TryGetFolderFromPathAsync(RutaArchivosConfiguracion);
                    // Obtener el StorageProvider (desde la ventana actual)
                    var storageProvider = this.StorageProvider;
                    if (storageProvider == null)
                        return;

                    // Configurar opciones de guardado
                    var options = new FilePickerSaveOptions
                    {
                        Title = "Guardar archivo de configuración de medidas",
                        DefaultExtension = "ini",
                        SuggestedFileName = System.IO.Path.GetFileName(TextBox_Archivo.Text),
                        FileTypeChoices = new[]
                        {
                        new FilePickerFileType("Archivos de configuración (*.ini)")
                        {
                            Patterns = new[] { "*.ini" }
                        }},
                        SuggestedStartLocation = carpetaInicio
                    };

                    // Abrir el diálogo
                    var file = await storageProvider.SaveFilePickerAsync(options);
                    // Procesar resultado
                    if (file != null)
                    {
                        // Se ha pulsado guardar
                        TextBox_Archivo.Text = file.Path.LocalPath; ;
                        RutaArchivosConfiguracion = Path.GetDirectoryName(file.Path.LocalPath) ?? "";                 // Si fuera nulo tomaria el valor vacío
                                                                                                                      //MiConfiguracion = new IniFile(TextBox_Archivo.Text);
                        Grabar_A_Archivo_Ini(TextBox_Archivo.Text);
                        configuracion_original.CopiarDesde(configuracion);
                    }
                }
                else
                {
                    // Los datos de los campos no se han podido trasladar a configuración.
                    await MessageBoxManager.GetMessageBoxStandard("ERROR", $"Los datos figurados no se han podido trasladar a configuración.", ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowWindowDialogAsync(this);
                }
            }
            else
            {
                // Los datos de los campos no son convertibles a la variable configuracion. Errores
                await MessageBoxManager.GetMessageBoxStandard("ERROR", $"HAY ERRORES EN LOS DATOS DEL FORMULARIO Y NO ES UNA CONFIGURACIÓN VÁLIDA. \nError en el campo: {resultado}.", ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowWindowDialogAsync(this);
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




        private async void Aceptar_Click(object sender, RoutedEventArgs e)
        {
            // Intentaré construir la variable configuracion de la clase Configuracion
            string resultado = await Analizar_validez_datos_introducidos();
            if (resultado == "")
            {
                // No ha habido errores al analizar los datos introducidos. Los paso a configuración
                if (Pasar_campos_a_configuracion())
                {

                    if (!configuracion.EsIgual(configuracion_original))
                    {
                        // Ha habido cambios
                        var grabar = await MessageBoxManager.GetMessageBoxStandard("Confirmar la salida", "Han cambiado los datos y no se ha guardado. ¿Desea salir sin guardar?", ButtonEnum.YesNo, MsBox.Avalonia.Enums.Icon.Warning).ShowWindowDialogAsync(this);
                        if (grabar == ButtonResult.Yes)
                        {
                            // Elijo salir pese a que no se han guardado los datos
                            TextBox_Archivo.Text = "";
                            archivo_configuracion = TextBox_Archivo.Text;
                            Close(true);
                        }
                    }
                    else
                    {
                        // no ha habido cambios en los datos del formulario
                        archivo_configuracion = TextBox_Archivo.Text;
                        Close(true);
                    }
                }
                else
                {
                    // Los datos de los campos no se han podido trasladar a configuración.
                    await MessageBoxManager.GetMessageBoxStandard("ERROR", $"Los datos figurados no se han podido trasladar a configuración.", ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowWindowDialogAsync(this);
                }
            }
            else
            {
                // Los datos de los campos no son convertibles a la variable configuracion. Errores
                await MessageBoxManager.GetMessageBoxStandard("ERROR", $"HAY ERRORES EN LOS DATOS DEL FORMULARIO Y NO ES UNA CONFIGURACIÓN VÁLIDA. Error en el campo: {resultado}.", ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowWindowDialogAsync(this);
            }
        }


        private async void Seleccionar_Directorio_Capturas_Click(object sender, RoutedEventArgs e)
        {
            // Seleccionar la ruta de grabado de capturas por dialogo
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


            // Obtener el StorageProvider (desde la ventana actual)
            var storageProvider = this.StorageProvider;

            if (storageProvider == null)
                return;

            // Configurar opciones
            var options = new FolderPickerOpenOptions
            {
                Title = "Selecciona una carpeta de grabacion de las capturas",
                AllowMultiple = false,
                SuggestedStartLocation = await storageProvider.TryGetFolderFromPathAsync(cadena)
            };

            // Abrir el diálogo
            var folders = await storageProvider.OpenFolderPickerAsync(options);

            // Procesar resultado
            if (folders.Count >= 1)
            {
                var selectedFolder = folders[0];
                TextBox_ruta_capturas.Text = selectedFolder.Path.LocalPath;
            }
        }




        private async void Ayuda_transformacionTensionReal_Click(object sender, RoutedEventArgs e)
        {
            WindowAyudaConfiguracion wdwAyudaConfiguracion = new WindowAyudaConfiguracion();
            bool? resultado = await wdwAyudaConfiguracion.ShowDialog<bool?>(TopLevel.GetTopLevel(this) as Window);
        }





        private void Cancelar_Click(object sender, RoutedEventArgs e)
        {
            Close(false);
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
            //Insertar_comentarios(archivo);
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

        private async Task<string> Analizar_validez_datos_introducidos()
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
                        if (await MessageBoxManager.GetMessageBoxStandard("Información", "El directorio para capturas no existe. ¿Crear el directorio?", ButtonEnum.YesNo, MsBox.Avalonia.Enums.Icon.Info).ShowWindowDialogAsync(this) == ButtonResult.Yes)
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
                    num_double= double.Parse(Item);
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


        private void Insertar_comentarios(string archivo)
        {
            // Inserto los comentarios en el archivo ini
            var lineas = File.ReadAllLines(archivo).ToList();

            // Mejoro el aspecto de "="
            for (int i = 0; i < lineas.Count; i++)
            {
                lineas[i] = lineas[i].Replace("=".ToString(), " = ");
            }


            // voy insertando comentarios
            for (int i = 0; i < lineas.Count; i++)
            {
                if (lineas[i].Contains("ruta_capturas ="))
                {
                    // Insertar el texto en la posición anterior (i-1)
                    lineas.Insert(i, "\n# Para configurar donde grabar las capturas. => [String]");
                    i = i + 1;
                    break;
                }
            }

            for (int i = 0; i < lineas.Count; i++)
            {
                if (lineas[i].Contains("uri ="))
                {
                    // Insertar el texto en la posición anterior (i-1)
                    lineas.Insert(i, "\n# uri del dispositivo. Para RPI será normalmente ('local:'). Para captura remota p.e. ('ip:rpiJMCC.local'). => [String]");
                    i = i + 1;
                    break;
                }
            }

            for (int i = 0; i < lineas.Count; i++)
            {
                if (lineas[i].Contains("TipoPlaca ="))
                {
                    // Insertar el texto en la posición anterior (i-1)
                    lineas.Insert(i, "\n# Versión de la placa utilizada Tomará los valores => [(Versión 1 ó Versión 5 ó Versión 106]. => [String]");
                    i = i + 1;
                    break;
                }
            }

            for (int i = 0; i < lineas.Count; i++)
            {
                if (lineas[i].Contains("TipoMedida ="))
                {
                    // Insertar el texto en la posición anterior (i-1)
                    lineas.Insert(i, "# Tipo de medida continua o por eventos. La continua da mensajes en pantalla pero no graba datos. Tomará los valores => [Continua ó Eventos]. => [String]");
                    i = i + 1;
                    break;
                }
            }


            for (int i = 0; i < lineas.Count; i++)
            {
                if (lineas[i].Contains("ComprimirCapturas ="))
                {
                    // Insertar el texto en la posición anterior (i-1)
                    lineas.Insert(i, "# Configurar si los archivos de captura se meten en un zip o no. Para ahorrar espacio. => [True o False]");
                    i = i + 1;
                    break;
                }
            }

            for (int i = 0; i < lineas.Count; i++)
            {
                if (lineas[i].Contains("SegundosBuffer ="))
                {
                    // Insertar el texto en la posición anterior (i-1)
                    lineas.Insert(i, "# Segundos que se almacenan en el bufer de cada medidas (cada cuanto se lee el AD7606). Depende del tamaño de la muestra que es el que se configura. => [Float]");
                    lineas.Insert(i + 1, "# Para poder calcular el RMS debe ser mayor de 0,1 (100 milisegundos)");
                    i = i + 2;
                    break;
                }
            }

            for (int i = 0; i < lineas.Count; i++)
            {
                if (lineas[i].Contains("[MEDIDAS]"))
                {
                    // Insertar el texto en la posición anterior (i-1)
                    lineas.Insert(i, "# Apartado para configurar parámetros generales de las medidas");
                    i = i + 1;
                    break;
                }
            }

            for (int i = 0; i < lineas.Count; i++)
            {
                if (lineas[i].Contains("Canales ="))
                {
                    // Insertar el texto en la posición anterior (i-1)
                    lineas.Insert(i, "# Canales tenidos en cuenta y que se quieren medir (1..8). => [Array]");
                    i = i + 1;
                    break;
                }
            }

            for (int i = 0; i < lineas.Count; i++)
            {
                if (lineas[i].Contains("CanalesDiferenciales ="))
                {
                    // Insertar el texto en la posición anterior (i-1)
                    lineas.Insert(i, "# Array de Pares de canales diferenciales. Array Vacio si no hubiera. Por ejemplo [[1,2], [5,6]]. => [Array de Pares]");
                    i = i + 1;
                    break;
                }
            }

            for (int i = 0; i < lineas.Count; i++)
            {
                if (lineas[i].Contains("CanalesIntensidad ="))
                {
                    // Insertar el texto en la posición anterior (i-1)
                    lineas.Insert(i, "# Canales que miden intensidad para que se aplique la transformacion de intensidad. => [Array de canales]");
                    i = i + 1;
                    break;
                }
            }

            for (int i = 0; i < lineas.Count; i++)
            {
                if (lineas[i].Contains("OffsetCanales ="))
                {
                    // Insertar el texto en la posición anterior (i-1)
                    lineas.Insert(i, "# Valores, para cada canal (V), que esta desplazada la medida. Por ejemplo en algún caso una entrada de 2,5 voltios corresponde a un cero. => [Array de Float]");
                    i = i + 1;
                    break;
                }
            }

            for (int i = 0; i < lineas.Count; i++)
            {
                if (lineas[i].Contains("Oversampling ="))
                {
                    // Insertar el texto en la posición anterior (i-1)
                    lineas.Insert(i, "# Configuración de oversampling [1, 2, 4, 8, 16, 32, 64] .....  => [Entero]");
                    i = i + 1;
                    break;
                }
            }

            for (int i = 0; i < lineas.Count; i++)
            {
                if (lineas[i].Contains("transformacionTensionIntensidad ="))
                {
                    // Insertar el texto en la posición anterior (i-1)
                    lineas.Insert(i, "# Coeficiente de transformacion de I a V ==> V = k * I   ==>  I = V / k.        => [Array de Float]");
                    lineas.Insert(i+1, "# Normalmente se figurará el valor de la resistencia de shunt");
                    i = i + 2;
                    break;
                }
            }

            for (int i = 0; i < lineas.Count; i++)
            {
                if (lineas[i].Contains("transformacionTensionReal ="))
                {
                    // Insertar el texto en la posición anterior (i-1)
                    lineas.Insert(i, "# Coeficiente de transformacion de la tension medida a la real VReal = k * VMedida  (depende de los conmutadores de la placa).  => [Array de Float]");
                    lineas.Insert(i+1, "  # Placa v5:");
                    lineas.Insert(i+2, "     # Valor tipico: en la posición de 10 CC = 1.0n");
                    lineas.Insert(i+3, "     # Valor tipico: en la posición de 100 CC = 11.2127");
                    lineas.Insert(i+4, "     # Valor tipico: en la posición de 100 CA = 12.10526");
                    lineas.Insert(i+5, "     # Valor tipico: en la posición de 430 CA = 135.73345");
                    lineas.Insert(i+6, "  # Placa v1:");
                    lineas.Insert(i+7, "     # Valor tipico: en la posición de 10 CC = 1.0");
                    lineas.Insert(i+8, "     # Valor tipico: en la posición de 100 CC = 11n");
                    lineas.Insert(i+9, "     # Valor tipico: en la posición de 100 CA = 12.10526");
                    lineas.Insert(i+10, "     # Valor tipico: en la posición de 430 CA = 133.15786");
                    i = i + 11;
                    break;
                }
            }

            for (int i = 0; i < lineas.Count; i++)
            {
                if (lineas[i].Contains("CalcularRMS ="))
                {
                    // Insertar el texto en la posición anterior (i-1)
                    lineas.Insert(i, "# Se indica si calcular el RMS en el estado de los canales  => [Array de booleanos]");
                    i = i + 1;
                    break;
                }
            }

            for (int i = 0; i < lineas.Count; i++)
            {
                if (lineas[i].Contains("ValoresConsiderarVariacion = "))
                {
                    // Insertar el texto en la posición anterior (i-1)
                    lineas.Insert(i, "# Umbral de ruido. Valores (en lo que mida el canal - V ó A), para cada canal, para determinar la variación máxima para considerar que la señal no ha variado. => [Array de Float] ");
                    i = i + 1;
                    break;
                }
            }

            for (int i = 0; i < lineas.Count; i++)
            {
                if (lineas[i].Contains("[MEDIDAS_EVENTOS]"))
                {
                    // Insertar el texto en la posición anterior (i-1)
                    lineas.Insert(i, "# Apartado de configuración de las medidas por eventos ");
                    i = i + 1;
                    break;
                }
            }
            for (int i = 0; i < lineas.Count; i++)
            {
                if (lineas[i].Contains("UmbralesEventos ="))
                {
                    // Insertar el texto en la posición anterior (i-1)
                    lineas.Insert(i, "# Valores instantaneos (en lo que mida el canal - V ó A), para cada canal, que si se sobrepasan supone un evento (CH1 en adelante) ");
                    lineas.Insert(i+1, "# En el caso de un par diferencial, el umbral basta con ser figurado en el primer canal del par.  => [Array de Float]");
                    i = i + 2;
                    break;
                }
            }

            for (int i = 0; i < lineas.Count; i++)
            {
                if (lineas[i].Contains("TiempoCapturaEventos ="))
                {
                    // Insertar el texto en la posición anterior (i-1)
                    lineas.Insert(i, "# Microsegundos de buffer. Número de microsegundos de medidas almacenadas en la cola antes de ocurrir un evento (pre evento). => [Entero]");
                    i = i + 1;
                    break;
                }
            }

            for (int i = 0; i < lineas.Count; i++)
            {
                if (lineas[i].Contains("TiempoCapturaPostEventos ="))
                {
                    // Insertar el texto en la posición anterior (i-1)
                    lineas.Insert(i, "# Número de microsegundos de medidas a almacenar despues de ocurrir un evento (post evento). => [Entero]");
                    i = i + 1;
                    break;
                }
            }

            for (int i = 0; i < lineas.Count; i++)
            {
                if (lineas[i].Contains("GrabarEstadoCanales ="))
                {
                    // Insertar el texto en la posición anterior (i-1)
                    lineas.Insert(i, "# Se indicará si grabar archivo de variaciones en el estado de los canales => [True o False]");
                    i = i + 1;
                    break;
                }
            }

            for (int i = 0; i < lineas.Count; i++)
            {
                if (lineas[i].Contains("[MEDIDAS_CONTINUA]"))
                {
                    // Insertar el texto en la posición anterior (i-1)
                    lineas.Insert(i, "# Apartado de configuración de las medidas continuas ");
                    i = i + 1;
                    break;
                }
            }

            for (int i = 0; i < lineas.Count; i++)
            {
                if (lineas[i].Contains("GrabarVariaciones ="))
                {
                    // Insertar el texto en la posición anterior (i-1)
                    lineas.Insert(i, "# Se indicará si grabar archivo de variaciones en el estado de los canales => [True o False]");
                    i = i + 1;
                    break;
                }
            }

            for (int i = 0; i < lineas.Count; i++)
            {
                if (lineas[i].Contains("MilisegundosEntreMedidas ="))
                {
                    // Insertar el texto en la posición anterior (i-1)
                    lineas.Insert(i, "# Milisegundos entre la toma de medidas de los canales. => [Entero] ");
                    lineas.Insert(i+1, "# No deberia ser menos de 100 para poder calcular el RMS de 50 Hz)");
                    i = i + 2;
                    break;
                }
            }

            for (int i = 0; i < lineas.Count; i++)
            {
                if (lineas[i].Contains("MilisegundosOnda ="))
                {
                    // Insertar el texto en la posición anterior (i-1)
                    lineas.Insert(i, "Longitud de la onda mostrada. TAmaño almacenado en la Cola. => [Entero]");
                    i = i + 1;
                    break;
                }
            }

            for (int i = 0; i < lineas.Count; i++)
            {
                if (lineas[i].Contains("MilisegundosBuffer ="))
                {
                    // Insertar el texto en la posición anterior (i-1)
                    lineas.Insert(i, "# Numero de milisegundos almacenados en el buffer. Cada cuantos milisegundos se mide y por lo tanto se actualiza la onda (pantalla). => [Entero]");
                    lineas.Insert(i + 1, "# No deberia ser menos de 100 para poder calcular el RMS de 50 Hz)");
                    i = i + 2;
                    break;
                }
            }
            // Guardar de vuelta
            File.WriteAllLines(archivo, lineas);

        }

    }
}
