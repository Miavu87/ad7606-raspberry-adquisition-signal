using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;


// Esta clase se ha basado en ideas de Gemini. Adaptada a mis necesidades


public class IioScanner
{
    private const int IioPort = 30431;

    public async Task<string> BuscarRaspberryIioAsync(string baseIp = "192.168.1")
    {
        Console.WriteLine($"Escaneando rango {baseIp}.1 - 255...");

        var tareas = new List<Task<(string ip, bool encontrada)>>();

        for (int i = 1; i <= 255; i++)
        {
            string ip = $"{baseIp}.{i}";
            tareas.Add(ProbarPuertoAsync(ip, IioPort));
        }

        // Ejecutamos todas las comprobaciones en paralelo para que sea instantáneo
        var resultados = await Task.WhenAll(tareas);

        foreach (var resultado in resultados)
        {
            if (resultado.encontrada)
            {
                Console.WriteLine($"\n¡Raspberry detectada en: {resultado.ip}!");
                return resultado.ip;
            }
        }

        return null;
    }

    private async Task<(string ip, bool encontrada)> ProbarPuertoAsync(string ip, int puerto)
    {
        using (var client = new TcpClient())
        {
            try
            {
                // Timeout corto de 500ms para no esperar demasiado
                var task = client.ConnectAsync(ip, puerto);
                if (await Task.WhenAny(task, Task.Delay(500)) == task)
                {
                    await task; // Completar la conexión
                    return (ip, true);
                }
            }
            catch
            {
                // Ignorar errores de conexión (puerto cerrado o IP inexistente)
            }
            return (ip, false);
        }
    }


    public List<string> ObtenerRaizIP()
    {
        List<string> resultado = new List<string>();
        try
        {
            // 1. Buscamos la IP IPv4 activa que no sea la de loopback (127.0.0.1)
            var host = Dns.GetHostEntry(Dns.GetHostName());
            var Ips = host.AddressList;
            foreach (var ip in Ips)
            {
                if ((ip.AddressFamily == AddressFamily.InterNetwork) && !IPAddress.IsLoopback(ip))
                {
                    // ip de red y no loopback (127.XXX)
                    string ipString = ip.ToString(); // Ejemplo: "192.168.45.21"

                    // 2. Encontramos el índice del último punto
                    int ultimoPunto = ipString.LastIndexOf('.');

                    // 3. Cortamos la cadena para obtener "192.168.45"

                    resultado.Add(ipString[..ultimoPunto]);
                }

            }

        }
        catch (Exception ex)
        {
            Console.WriteLine("Error detectando la IP: " + ex.Message);
        }

        return resultado; // Valor de respaldo (fallback)
    }

}