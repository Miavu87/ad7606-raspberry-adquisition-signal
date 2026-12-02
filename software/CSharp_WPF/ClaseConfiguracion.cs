using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Captura_Eventos_AD7606
{
    public class ConfiguracionMedidas
    {
        // ############ CONFIGURACIONES QUE SE LEEN DEL ARCHIVO CONFIG.INI ############
        // Configuracion de la aplicacion
        public string ruta_capturas { get; set; }                               // Para configurar donde grabar las capturas
        public string uri { get; set; }                                         // uri del dispositivo. Para RPI será ('local:')
        private string _TipoPlaca;
        public string TipoPlaca                                                 // Versión de la placa utilizada Tomará los valores => [(Versión 1 ó Versión 5 ó Versión 106]
        {
            get => _TipoPlaca;
            set
            {
                // Solo actuamos si el valor realmente cambió
                if (_TipoPlaca != value)
                {
                    _TipoPlaca = value;
                    switch (_TipoPlaca)
                    {
                        case "Versión 1":
                            tension_central_entrada_ad7606 = 0.0;
                            break;
                        case "Versión 5":
                            tension_central_entrada_ad7606 = 0.0;
                            break;
                        case "Versión 106":
                            tension_central_entrada_ad7606 = 2.5;
                            break;
                    }
                }
            }
        }
        public string TipoMedida { get; set; }
        public bool ComprimirCapturas { get; set; }                             // Configurar si los archivos de captura se metren en un zip o no. Para ahorrar espacio
        public double SegundosBuffer { get; set; }                              // Segundos que se almacenan en el bufer de las medidas. Depende del tamaño de la muestra que es el que se configura

        // Configuracion general  de las medidas
        public List<int> Canales { get; set; }                                  // Canales tenidos en cuenta y almacenados (1..8)    
        public List<int[]> CanalesDiferenciales { get; set; }                   // Array de Pares de canales diferenciales. Array Vacio si no hubiera.
        public List<int> CanalesIntensidad { get; set; }                        // Canales que miden intensidad para aplicar la transformacion de intensidad   
        public List<double> OffsetCanales { get; set; }                         // Valores, para cada canal (V), que esta desplazada la medida. Por ejemplo en algún caso una entrada de 2,5 voltios corresponde a un ceroo (CH1 en adelante) 
        public int Oversampling { get; set; }                                   // Configuración de oversampling[1, 2, 4, 8, 16, 32, 64]
        public List<double> transformacionTensionIntensidad { get; set; }       // Coeficientes de transformacion de I a V ==> V = k * I
        public List<double> transformacionTensionReal { get; set; }             // Coeficientes de transformacion de lo medido a lo real
        public List<bool> CalcularRMS { get; set; }                             // Calcular el valor RMS (eficaz) en el estado de los canales
        public List<double> ValoresConsiderarVariacion { get; set; }            // Valores (en lo que mida el canal), para cada canal, para determinar la variación máxima para considerar que la señal no ha variado  

        // Configuracion de las medidas de eventos
        public List<double> UmbralesEventos { get; set; }                       // Valores, para cada canal (V ó A), que si se sobrepasan supone un evento (CH1 en adelante) 
        public int TiempoCapturaEventos { get; set; }                           // Número de microsegundos de medidas almacenadas en la cola al ocurrir un evento (pre evento)
        public int TiempoCapturaPostEventos { get; set; }                       // Número de microsegundos de medidas a trasmitir despues de ocurrir un evento (post evento)
        public bool GrabarEstadoCanales { get; set; }                           // Grabar las variaciones en el estado de los canales

        // Configuracion de las medidas continuas
        public bool GrabarVariaciones { get; set; }                             // Se indicará si grabar archivo de variaciones en el estado de los canales
        public int MilisegundosEntreMedidas { get; set; }                       // Milisegundos entre la toma de medidas de los canales (entero)

        // Configuracion del pseudo osciloscopio
        public int MilisegundosOnda { get; set; }                              // Longitud de la onda mostrada. TAmaño almacenado en la Cola
        public double MilisegundosBuffer { get; set; }                         // Numero de milisegundos almacenados en el buffer. Cada cuantos milisegundos se mide y por lo tanto se actualiza la onda (pantalla)

        public double nanos_evento { get; set; }                                // nanos a los que se produce el evento. Solo tiene uso en configuraciones de los archivos NPZ
        public string Fecha_evento { get; set; }                                // Fecha y hora a los que se produce el evento. Solo tiene uso en configuraciones de los archivos NPZ


        // ############ CONFIGURACIONES QUE NO SE LEEN DEL ARCHIVO CONFIG.INI PERO QUE SON VALORES DERIVADOS DE ESTOS ############
        public double tension_central_entrada_ad7606 = 0.0;                     // Tension de salida en la que se centra la señal que acomete al AD7606. Por ciruito es 2.5 en la placa v106
                                                                                // Se actualiza cuando cambia TipoPlaca


        public ConfiguracionMedidas()
        {

            Canales = new List<int>();
            CanalesDiferenciales = new List<int[]>();
            CanalesIntensidad = new List<int>();
            OffsetCanales = new List<double>();                                // Configuración de oversampling[1, 2, 4, 8, 16, 32, 64]
            transformacionTensionIntensidad = new List<double>();
            transformacionTensionReal = new List<double>();
            CalcularRMS = new List<bool>();
            ValoresConsiderarVariacion = new List<double>();
            UmbralesEventos = new List<double>();
        }



        public ConfiguracionMedidas(ConfiguracionMedidas A_copiar)
        {
            CopiarDesde(A_copiar);
        }


        public void CopiarDesde(ConfiguracionMedidas copiar)
        {
            // Necesito hacer copia profunda para no tener referencia y poder tener dos variables independientes
            ruta_capturas = copiar.ruta_capturas;
            uri = copiar.uri;
            TipoPlaca = copiar.TipoPlaca;
            TipoMedida = copiar.TipoMedida;
            ComprimirCapturas = copiar.ComprimirCapturas;
            SegundosBuffer = copiar.SegundosBuffer;

            Canales = new List<int>(copiar.Canales);
            CanalesDiferenciales = new List<int[]>(copiar.CanalesDiferenciales);
            CanalesIntensidad = new List<int>(copiar.CanalesIntensidad);
            OffsetCanales = new List<double>(copiar.OffsetCanales);
            Oversampling = copiar.Oversampling;
            transformacionTensionIntensidad = new List<double>(copiar.transformacionTensionIntensidad);
            transformacionTensionReal = new List<double>(copiar.transformacionTensionReal);
            CalcularRMS = new List<bool>(copiar.CalcularRMS);
            ValoresConsiderarVariacion = new List<double>(copiar.ValoresConsiderarVariacion);

            UmbralesEventos = new List<double>(copiar.UmbralesEventos);
            TiempoCapturaEventos = copiar.TiempoCapturaEventos;
            TiempoCapturaPostEventos = copiar.TiempoCapturaPostEventos;
            GrabarEstadoCanales = copiar.GrabarEstadoCanales;

            GrabarVariaciones = copiar.GrabarVariaciones;
            MilisegundosEntreMedidas = copiar.MilisegundosEntreMedidas;

            MilisegundosOnda = copiar.MilisegundosOnda;
            MilisegundosBuffer = copiar.MilisegundosBuffer;

            nanos_evento = copiar.nanos_evento;
            Fecha_evento = copiar.Fecha_evento;
        }

        public bool EsIgual(ConfiguracionMedidas segunda)
        {
            // Compara todos los campos entre dos variables de la clase
            bool esigual = false;
            if (segunda == null) return false;
            esigual = ruta_capturas == segunda.ruta_capturas &&
                    uri == segunda.uri &&
                    TipoPlaca == segunda.TipoPlaca &&
                    TipoMedida == segunda.TipoMedida &&
                    ComprimirCapturas == segunda.ComprimirCapturas &&
                    SegundosBuffer == segunda.SegundosBuffer &&

                    Canales.SequenceEqual(segunda.Canales) &&
                    //CanalesDiferenciales.SequenceEqual(segunda.CanalesDiferenciales) &&
                    CanalesIntensidad.SequenceEqual(segunda.CanalesIntensidad) &&
                    OffsetCanales.SequenceEqual(segunda.OffsetCanales) &&
                    Oversampling == segunda.Oversampling &&
                    transformacionTensionIntensidad.SequenceEqual(segunda.transformacionTensionIntensidad) &&
                    transformacionTensionReal.SequenceEqual(segunda.transformacionTensionReal) &&
                    CalcularRMS.SequenceEqual(segunda.CalcularRMS) &&
                    ValoresConsiderarVariacion.SequenceEqual(segunda.ValoresConsiderarVariacion) &&

                    UmbralesEventos.SequenceEqual(segunda.UmbralesEventos) &&
                    TiempoCapturaEventos == segunda.TiempoCapturaEventos &&
                    TiempoCapturaPostEventos == segunda.TiempoCapturaPostEventos &&
                    GrabarEstadoCanales == segunda.GrabarEstadoCanales &&

                    GrabarVariaciones == segunda.GrabarVariaciones &&
                    MilisegundosEntreMedidas == segunda.MilisegundosEntreMedidas &&

                    MilisegundosOnda == segunda.MilisegundosOnda &&
                    MilisegundosBuffer == segunda.MilisegundosBuffer &&
                    nanos_evento == segunda.nanos_evento &&
                    Fecha_evento == segunda.Fecha_evento;


            // El campo lista de canales diferenciales hay que tratarlo de otra manera
            esigual = esigual && (CanalesDiferenciales.Count == segunda.CanalesDiferenciales.Count) &&
                            CanalesDiferenciales.Zip(segunda.CanalesDiferenciales, (elem1, elem2) => elem1.SequenceEqual(elem2)).All(x => x);
            return esigual;
        }


        public string ExportarValores_cadena()
        {
            // Exporta los valores en el formato cadena: clave=valor; clave2=valor2....
            string cadena = "";

            cadena = "ruta_capturas=" + ruta_capturas;
            cadena += "; uri=" + uri;
            cadena += "; TipoPlaca=" + TipoPlaca;
            cadena += "; TipoMedida=" + TipoMedida;
            cadena += "; ComprimirCapturas=" + ComprimirCapturas.ToString();
            cadena += "; SegundosBuffer=" + SegundosBuffer.ToString(CultureInfo.InvariantCulture);

            cadena += "; Canales=" + "[" + String.Join(", ", Canales) + "]";
            cadena += "; CanalesDiferenciales=" + "[" + string.Join(", ", CanalesDiferenciales.Select(a => "[" + string.Join(",", a) + "]")) + "]"; ;
            cadena += "; CanalesIntensidad=" + "[" + String.Join(", ", CanalesIntensidad) + "]";
            cadena += "; OffsetCanales=" + "[" + String.Join(", ", OffsetCanales.Select(v => v.ToString(CultureInfo.InvariantCulture))) + "]";
            cadena += "; Oversampling=" + Oversampling.ToString();
            cadena += "; transformacionTensionIntensidad=" + "[" + String.Join(", ", transformacionTensionIntensidad.Select(v => v.ToString(CultureInfo.InvariantCulture))) + "]";
            cadena += "; transformacionTensionReal=" + "[" + String.Join(", ", transformacionTensionReal.Select(v => v.ToString(CultureInfo.InvariantCulture))) + "]";
            cadena += "; CalcularRMS=" + "[" + String.Join(", ", CalcularRMS) + "]";
            cadena += "; ValoresConsiderarVariacion=" + "[" + String.Join(", ", ValoresConsiderarVariacion.Select(v => v.ToString(CultureInfo.InvariantCulture))) + "]";

            cadena += "; UmbralesEventos=" + "[" + String.Join(", ", UmbralesEventos.Select(v => v.ToString(CultureInfo.InvariantCulture))) + "]";
            cadena += "; TiempoCapturaEventos=" + TiempoCapturaEventos.ToString();
            cadena += "; TiempoCapturaPostEventos=" + TiempoCapturaPostEventos.ToString();
            cadena += "; GrabarEstadoCanales=" + GrabarEstadoCanales.ToString();

            cadena += "; GrabarVariaciones=" + GrabarVariaciones.ToString();
            cadena += "; MilisegundosEntreMedidas=" + MilisegundosEntreMedidas.ToString();

            cadena += "; MilisegundosOnda=" + MilisegundosOnda.ToString();
            cadena += "; MilisegundosBuffer=" + MilisegundosBuffer.ToString();

            cadena += "; nanos_evento=" + nanos_evento.ToString(CultureInfo.InvariantCulture);
            cadena += "; Fecha_evento=" + Fecha_evento;

            return cadena;
        }


        public Dictionary<string, string> ExportarValores_diccionario()
        {
            // Exporta los valores en el formato clave:valor y separados por ";"
            Dictionary<string, string> diccionario = new Dictionary<string, string>();
            string cadena = "";
            diccionario.Add("ruta_capturas", ruta_capturas);
            diccionario.Add("uri", uri);
            diccionario.Add("TipoPlaca", TipoPlaca);
            diccionario.Add("TipoMedida", TipoMedida);
            diccionario.Add("ComprimirCapturas", ComprimirCapturas.ToString());
            diccionario.Add("SegundosBuffer", SegundosBuffer.ToString());

            diccionario.Add("Canales", "[" + String.Join(", ", Canales) + "]");
            diccionario.Add("CanalesDiferenciales", "[" + string.Join(", ", CanalesDiferenciales.Select(a => "[" + string.Join(",", a) + "]")) + "]");
            diccionario.Add("CanalesIntensidad", "[" + String.Join(", ", CanalesIntensidad) + "]");
            diccionario.Add("OffsetCanales", "[" + String.Join(", ", OffsetCanales) + "]");
            diccionario.Add("Oversampling", Oversampling.ToString());
            diccionario.Add("transformacionTensionIntensidad", "[" + String.Join(", ", transformacionTensionIntensidad) + "]");
            diccionario.Add("transformacionTensionReal", "[" + String.Join(", ", transformacionTensionReal) + "]");
            diccionario.Add("CalcularRMS", "[" + String.Join(", ", CalcularRMS) + "]");
            diccionario.Add("ValoresConsiderarVariacion", "[" + String.Join(", ", ValoresConsiderarVariacion) + "]");

            diccionario.Add("UmbralesEventos", "[" + String.Join(", ", UmbralesEventos) + "]");
            diccionario.Add("TiempoCapturaEventos", TiempoCapturaEventos.ToString());
            diccionario.Add("TiempoCapturaPostEventos", TiempoCapturaPostEventos.ToString());
            diccionario.Add("GrabarEstadoCanales", GrabarEstadoCanales.ToString());

            diccionario.Add("GrabarVariaciones", GrabarVariaciones.ToString());
            diccionario.Add("MilisegundosEntreMedidas", MilisegundosEntreMedidas.ToString());

            diccionario.Add("MilisegundosOnda", MilisegundosOnda.ToString());
            diccionario.Add("MilisegundosBuffer", MilisegundosBuffer.ToString());

            diccionario.Add("nanos_evento", nanos_evento.ToString());
            diccionario.Add("Fecha_evento", Fecha_evento);

            return diccionario;
        }


        public void Cargar_valores_desde_cadena(string valores)
        {
            // Desde una cadena del tipo "clave1= valor; clave2=valor;..." asigno los valores a las variables de la clase
            string[] claves = valores.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            string[] elem;
            string nombre;
            string valor;
            int resultado_int;
            bool resultado;
            String cadena;
            String[] elementos;

            foreach (var clave in claves)
            {
                elem = clave.Split(new[] { '=' }, StringSplitOptions.RemoveEmptyEntries);
                if (elem.Length == 2)
                {
                    nombre = elem[0].Trim();
                    valor = elem[1].Trim();
                    switch (nombre)
                    {
                        case "ruta_capturas":
                            ruta_capturas = valor;
                            break;

                        case "uri":
                            uri = valor;
                            break;

                        case "TipoPlaca":
                            TipoPlaca = valor;
                            break;

                        case "TipoMedida":
                            TipoMedida = valor;
                            break;

                        case "ComprimirCapturas":
                            bool.TryParse(valor, out resultado);
                            ComprimirCapturas = resultado;
                            break;

                        case "SegundosBuffer":
                            SegundosBuffer = double.Parse(valor.Replace(".", ",")); ;
                            break;

                        case "Canales":
                            cadena = valor;
                            Canales.Clear();
                            cadena = cadena.Replace("[", "");
                            cadena = cadena.Replace("]", "");
                            elementos = cadena.Split(",", StringSplitOptions.RemoveEmptyEntries);
                            foreach (string Item in elementos)
                            {
                                Canales.Add(int.Parse(Item));
                            }
                            break;

                        case "CanalesDiferenciales":
                            cadena = valor;
                            CanalesDiferenciales.Clear();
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
                                            CanalesDiferenciales.Add(par);
                                        }
                                        else
                                        {
                                            //temporal = temporal.Replace(temporal[0].ToString(), "");
                                            temporal = temporal.Remove(0, 1);
                                        }
                                    }
                                }
                            }
                            break;

                        case "CanalesIntensidad":
                            cadena = valor;
                            CanalesIntensidad.Clear();
                            cadena = cadena.Replace("[", "");
                            cadena = cadena.Replace("]", "");
                            elementos = cadena.Split(",", StringSplitOptions.RemoveEmptyEntries);
                            foreach (string Item in elementos)
                            {
                                CanalesIntensidad.Add(int.Parse(Item));
                            }
                            break;

                        case "OffsetCanales":
                            cadena = valor;
                            OffsetCanales.Clear();
                            cadena = cadena.Replace("[", "");
                            cadena = cadena.Replace("]", "");
                            cadena = cadena.Replace(",", ";");
                            cadena = cadena.Replace(".", ",");
                            elementos = cadena.Split(";", StringSplitOptions.RemoveEmptyEntries);
                            foreach (string Item in elementos)
                            {
                                OffsetCanales.Add(double.Parse(Item));
                            }
                            break;

                        case "Oversampling":
                            Int32.TryParse(valor, out resultado_int);
                            Oversampling = resultado_int;
                            break;

                        case "transformacionTensionIntensidad":
                            cadena = valor;
                            transformacionTensionIntensidad.Clear();
                            cadena = cadena.Replace("[", "");
                            cadena = cadena.Replace("]", "");
                            cadena = cadena.Replace(",", ";");
                            cadena = cadena.Replace(".", ",");
                            elementos = cadena.Split(";", StringSplitOptions.RemoveEmptyEntries);
                            foreach (string Item in elementos)
                            {
                                transformacionTensionIntensidad.Add(double.Parse(Item));
                            }
                            break;

                        case "transformacionTensionReal":
                            cadena = valor;
                            transformacionTensionReal.Clear();
                            cadena = cadena.Replace("[", "");
                            cadena = cadena.Replace("]", "");
                            cadena = cadena.Replace(",", ";");
                            cadena = cadena.Replace(".", ",");
                            elementos = cadena.Split(";", StringSplitOptions.RemoveEmptyEntries);
                            foreach (string Item in elementos)
                            {
                                transformacionTensionReal.Add(double.Parse(Item));
                            }
                            break;

                        case "CalcularRMS":
                            cadena = valor;
                            CalcularRMS.Clear();
                            cadena = cadena.Replace("[", "");
                            cadena = cadena.Replace("]", "");
                            cadena = cadena.Replace(",", ";");
                            cadena = cadena.Replace(".", ",");
                            elementos = cadena.Split(";", StringSplitOptions.RemoveEmptyEntries);
                            foreach (string Item in elementos)
                            {
                                bool.TryParse(valor, out resultado);
                                CalcularRMS.Add(resultado);
                            }
                            break;

                        case "ValoresConsiderarVariacion":
                            cadena = valor;
                            ValoresConsiderarVariacion.Clear();
                            cadena = cadena.Replace("[", "");
                            cadena = cadena.Replace("]", "");
                            cadena = cadena.Replace(",", ";");
                            cadena = cadena.Replace(".", ",");
                            elementos = cadena.Split(";", StringSplitOptions.RemoveEmptyEntries);
                            foreach (string Item in elementos)
                            {
                                ValoresConsiderarVariacion.Add(double.Parse(Item));
                            }
                            break;

                        case "UmbralesEventos":
                            cadena = valor;
                            UmbralesEventos.Clear();
                            cadena = cadena.Replace("[", "");
                            cadena = cadena.Replace("]", "");
                            cadena = cadena.Replace(",", ";");
                            cadena = cadena.Replace(".", ",");
                            elementos = cadena.Split(";", StringSplitOptions.RemoveEmptyEntries);
                            foreach (string Item in elementos)
                            {
                                UmbralesEventos.Add(double.Parse(Item));
                            }
                            break;

                        case "TiempoCapturaEventos":
                            Int32.TryParse(valor, out resultado_int);
                            TiempoCapturaEventos = resultado_int;
                            break;

                        case "TiempoCapturaPostEventos":
                            Int32.TryParse(valor, out resultado_int);
                            TiempoCapturaPostEventos = resultado_int;
                            break;

                        case "GrabarEstadoCanales":
                            bool.TryParse(valor, out resultado);
                            GrabarEstadoCanales = resultado;
                            break;

                        case "GrabarVariaciones":
                            bool.TryParse(valor, out resultado);
                            GrabarVariaciones = resultado;
                            break;

                        case "MilisegundosEntreMedidas":
                            Int32.TryParse(valor, out resultado_int);
                            MilisegundosEntreMedidas = resultado_int;
                            break;

                        case "MilisegundosOnda":
                            Int32.TryParse(valor, out resultado_int);
                            MilisegundosOnda = resultado_int;
                            break;

                        case "MilisegundosBuffer":
                            Int32.TryParse(valor, out resultado_int);
                            MilisegundosBuffer = resultado_int;
                            break;

                        case "nanos_evento":
                            nanos_evento = double.Parse(valor.Replace(".", ","));
                            break;

                        case "Fecha_evento":
                            Fecha_evento = valor;
                            break;
                    }
                }
            }
        }
    }
}
