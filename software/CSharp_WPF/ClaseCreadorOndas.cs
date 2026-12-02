using HarfBuzzSharp;
using NumSharp;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Markup;


namespace Captura_Eventos_AD7606
{
    public class ClaseCreadorOndas
    {
        public List<List<double>> Cola = new List<List<double>>();
        public int frecuencia;


        public ClaseCreadorOndas()
        {
            // Creo las sublistas para los datos de timespamp y los canales
            for (int i = 0; i < Cola.Count; i++)
            {
                // Borrar datos por si los hubiera
                Cola[i].Clear();
            }

            for (int i = Cola.Count; i < 9; i++)
            {
                // Por si acaso, por error o al principio, existireran menos de 9 listas para los datos
                Cola.Add(new List<double>());
            }
        }



        private List<double> Generar_Lista_Tiempos(int n_elementos = 20000, double nanos_iniciales = 0, int micros_separacion = 100)
        {
            List<double> valores = new List<double>();
            for (int i = 0; i < n_elementos; i++)
            {
                valores.Add(nanos_iniciales + i * micros_separacion * 1000.0);
            }
            return valores;
        }




        private List<double> Generar_Lista_Senoidal(int n_elementos = 20000, double amplitud = 1, double offset = 0, double ciclos = 1, int fase = 0)
        {
            
            List<double> valores = new List<double>();
            for (int i = 0; i < n_elementos; i++)
            {
                valores.Add(1000 * (amplitud * Math.Sin(2 * Math.PI * ciclos * i / n_elementos + fase) + offset));
            }
            return valores;
        }



        private List<double> Generar_Lista_Senoidal_Por_Frecuencia(int n_elementos = 20000, double amplitud = 1, double offset = 0, int fase = 0, int micros_separacion = 100, int frecuencia = 50)
        {
            double tiempo = 2.0;            // Lo prehago para 2 segundos siempre de captura por si más adelante lo reahago para cualquier tiempo
            //  La separacion media entre muestra la tomo como de 100 microsegundos. Depende de eso calculo el numero de ciclos para p.e. 50 Hz  => 100 ciclos para 20000

            List<double> valores = new List<double>();

            double segundos = (double)n_elementos * micros_separacion / 1000000;
            double ciclos = segundos * frecuencia;
            for (int i = 0; i < n_elementos; i++)
            {
                valores.Add(1000 * (amplitud * Math.Sin(2 * Math.PI * ciclos * i / n_elementos + fase) + offset));
            }
            return valores;
        }



        private List<double> Generar_Lista_Cuadrada(int n_elementos = 20000, double amplitud_positiva = 1, double amplitud_negativa = -1, int ciclos = 1)
        {
            List<double> valores = new List<double>();

            int elementos_ciclo = (int)(n_elementos / ciclos);
            int elementos_semiciclo_positivo = (int)(elementos_ciclo / 2);
            int elementos_semiciclo_negativo = (int)(elementos_ciclo / 2);
            if (elementos_semiciclo_positivo + elementos_semiciclo_negativo != elementos_ciclo)
            {
                elementos_semiciclo_positivo += 1;
            }
            
            for (int i_c = 0; i_c < ciclos; i_c++)
            {
                for (int i_positivo = 0; i_positivo < elementos_semiciclo_positivo; i_positivo++)
                {
                    valores.Add(amplitud_positiva * 1000);
                }

                for (int i_negativo = 0; i_negativo < elementos_semiciclo_negativo; i_negativo++)
                {
                    valores.Add(amplitud_negativa * 1000);
                } 
            }

            while (valores.Count < n_elementos)
            {
                // Estandarizar el tamaño de la lista
                valores.Add(amplitud_negativa * 1000);
            
            }
            return valores;
        }


        private List<double> Generar_Lista_Cuadrada_Por_Frecuencia(int n_elementos = 20000, double amplitud_positiva = 1, double amplitud_negativa = -1, int micros_separacion = 100, int frecuencia = 50)
        {
            List<double> valores = new List<double>();

            double segundos = (double)n_elementos * micros_separacion / 1000000;
            double ciclos = segundos * frecuencia;

            int elementos_ciclo = (int)(n_elementos / ciclos);
            int elementos_semiciclo_positivo = (int)(elementos_ciclo / 2);
            int elementos_semiciclo_negativo = (int)(elementos_ciclo / 2);
            if (elementos_semiciclo_positivo + elementos_semiciclo_negativo != elementos_ciclo)
            {
                elementos_semiciclo_positivo += 1;
            }

            for (int i_c = 0; i_c < ciclos; i_c++)
            {
                for (int i_positivo = 0; i_positivo < elementos_semiciclo_positivo; i_positivo++)
                {
                    valores.Add(amplitud_positiva * 1000);
                }

                for (int i_negativo = 0; i_negativo < elementos_semiciclo_negativo; i_negativo++)
                {
                    valores.Add(amplitud_negativa * 1000);
                }
            }

            while (valores.Count < n_elementos)
            {
                // Estandarizar el tamaño de la lista
                valores.Add(amplitud_negativa * 1000);

            }
            return valores;
        }



        public void Generar_Medidas_Con_Variacion(int n_elementos = 20000, double nanos_iniciales = 0, int micros_separacion = 100, int frecuencia=50, int canal_alterado = 1)
        {
            //  La separacion media entre muestra la tomo como de 100 microsegundos. Depende de eso calculo el numero de ciclos para p.e. 50 Hz  => 100 ciclos para 20000
            int factor = 0;

            Generar_Medidas(n_elementos, nanos_iniciales, micros_separacion, frecuencia);

            for (int i = 0; i < Cola[canal_alterado].Count; i++)
            {

                Cola[canal_alterado][i] *= factor;
            }
        }




        public void Generar_Medidas_Con_Evento(int n_elementos = 20000, double nanos_iniciales = 0, int micros_separacion = 100, int frecuencia = 50, int canal_alterado = 1)
        {
            //  La separacion media entre muestra la tomo como de 100 microsegundos. Depende de eso calculo el numero de ciclos para p.e. 50 Hz  => 100 ciclos para 20000
            int factor = 10;
            Generar_Medidas(n_elementos, nanos_iniciales, micros_separacion, frecuencia);

            for (int i = 0; i < Cola[canal_alterado].Count; i++)
            {
                Cola[canal_alterado][i] *= factor;
            }
        }




        public void Generar_Medidas(int n_elementos = 20000, double nanos_iniciales = 0, int micros_separacion = 100, int frecuencia = 50)
        {
            //  La separacion media entre muestra la tomo como de 100 microsegundos. Depende de eso calculo el numero de ciclos para p.e. 50 Hz  => 100 ciclos para 20000
            Cola[0] = Generar_Lista_Tiempos(n_elementos, nanos_iniciales, micros_separacion);
            Cola[1] = Generar_Lista_Senoidal_Por_Frecuencia(n_elementos, 1.5, 0.0, 10, micros_separacion, frecuencia);
            Cola[2] = Generar_Lista_Senoidal_Por_Frecuencia(n_elementos, 2.5, 0.0, 20, micros_separacion, frecuencia);
            Cola[3] = Generar_Lista_Senoidal_Por_Frecuencia(n_elementos, 3.5, 0.0, 30, micros_separacion, frecuencia);
            Cola[4] = Generar_Lista_Senoidal_Por_Frecuencia(n_elementos, 4.5, 0.0, 40, micros_separacion, frecuencia);
            Cola[5] = Generar_Lista_Cuadrada_Por_Frecuencia(n_elementos, 1.5, -1.5, micros_separacion, frecuencia);
            Cola[6] = Generar_Lista_Cuadrada_Por_Frecuencia(n_elementos, 2.5, -2.5, micros_separacion, frecuencia);
            Cola[7] = Generar_Lista_Cuadrada_Por_Frecuencia(n_elementos, 3.5, -3.5, micros_separacion, frecuencia);
            Cola[8] = Generar_Lista_Cuadrada_Por_Frecuencia(n_elementos, 4.5, -4.5, micros_separacion, frecuencia);
        }

    }
}
