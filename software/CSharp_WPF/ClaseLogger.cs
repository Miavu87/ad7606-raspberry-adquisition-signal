using System;
using Microsoft.Extensions.Logging;
using System.IO;

namespace Captura_Eventos_AD7606
{
    public class AppLogger
    {
        private readonly string _ruta;
        private readonly string _nombre_archivo;
        private readonly string _archivo;
        private readonly LogLevel _nivelMinimo;


        public AppLogger(string ruta, string nombre_archivo, LogLevel nivelMinimo = LogLevel.Debug)
        {
            _ruta = ruta;
            _nivelMinimo = nivelMinimo;
            _archivo = _ruta + Path.DirectorySeparatorChar + nombre_archivo;
        }

        public void Debug(string msg) => Log(LogLevel.Debug, "DEBUG   ", msg);
        public void Info(string msg) => Log(LogLevel.Information, "INFO    ", msg);
        public void Warning(string msg) => Log(LogLevel.Warning, "WARNING ", msg);
        public void Error(string msg) => Log(LogLevel.Error, "ERROR   ", msg);
        public void Critical(string msg) => Log(LogLevel.Critical, "CRITICAL", msg);

        private void Log(LogLevel nivel, string etiqueta, string mensaje)
        {
            if (nivel < _nivelMinimo) return; // filtra por nivel mínimo

            string linea = $"{DateTime.Now:dd-MM-yyyy HH:mm:ss} | {etiqueta} | {mensaje}";
            Console.WriteLine(linea);
            File.AppendAllText(_archivo, linea + Environment.NewLine);
        }
    }
}
