// Copyright (C) 2026 JMCC
// SPDX-License-Identifier: GPL-3.0-or-later

using Avalonia.Controls;
using Avalonia.Controls.Documents;
using HarfBuzzSharp;
using iio;
using MsBox.Avalonia;
using MsBox.Avalonia.Enums;
using SharpConfig;
using System;
using System.Linq;
using System.Threading.Tasks;



// Clase para recoger todos los datos del dispositivo de lectura AD7606
public class IIODispositivo : IDisposable
{
    const int TIMEOUT_LECTURA = 2000;
    private Context _context;
    private Device _device;
    public IOBuffer buffer { get; set; }

    private readonly string _uri;
    private readonly string _deviceName;
    private readonly TimeSpan _refillTimeout = TimeSpan.FromSeconds(5);
    private readonly Window _parentWindow;

    public IIODispositivo(string uri, string deviceName, Window parentWindow)
    {
        _uri = uri;
        _deviceName = deviceName;
        _parentWindow = parentWindow;
    }



    public async Task<bool> Inicializar(string uri, string deviceName)
    {
        string valores_str;

        LiberarRecursos();

        try
        {
            _context = new Context(uri);
            if (_context == null)
            {
                await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(async () =>
                {
                    await MessageBoxManager.GetMessageBoxStandard("Error", "No se ha podido crear el contexto IIO", ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowWindowDialogAsync(_parentWindow);
                });
                Console.WriteLine("No se ha podido crear el contexto IIO");
                return false;
            }

            _device = _context.find_device("ad7606-8");

            valores_str = _device.find_channel("voltage0", false).find_attribute("scale_available").read().Split(' ').ToList().Last();
            foreach (Channel chn in _device.channels)
            {
                // Habilito los canales y pongo la escala máxima
                chn.enable();
                if (chn.id != "timestamp")
                {
                    chn.find_attribute("scale").write(valores_str);
                }
            }
            _context.set_timeout(TIMEOUT_LECTURA);

            

            //buffer = new IOBuffer(ad7606, Tamanobuffer);
        }

        catch (Exception ex)
        {
            // IMPORTANTE: Volver al hilo principal para mostrar el MessageBox. En Avalonia los MessageBox pertenecen al UI
            await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(async () =>
            {
                await MessageBoxManager.GetMessageBoxStandard("Error", "ERROR EN LA INICIALIZACIÓN DEL DISPOSITIVO. Excepción: " + ex.ToString(), ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowWindowDialogAsync(_parentWindow);
            });

            return false;
        }

        return true;

    }



    public async Task<bool> SetOversampling(int oversampling)
    {
        string valores_str;

        valores_str = _device.find_attribute("oversampling_ratio_available").read();
        if (valores_str.Split(' ').ToList().Contains(oversampling.ToString()))
        {
            // El valor de Oversampling está entre los posibles
            _device.find_attribute("oversampling_ratio").write(oversampling);
            return true;
        }
        else
        {
            // El valor de Oversampling NO está entre los posibles
            await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(async () =>
            {
                await MessageBoxManager.GetMessageBoxStandard("Error", "El valor figurado en Oversampling no es posible", ButtonEnum.Ok, MsBox.Avalonia.Enums.Icon.Error).ShowWindowDialogAsync(_parentWindow);
            });
            return false;
        }
    }



    public void CrearBuffer(uint tamano)
    {
        try { buffer?.Dispose(); } catch { /* ignorar errores al liberar */ }
        buffer = new IOBuffer(_device, tamano);
    }



    public IntPtr buffer_first_timestamp()
    {
        return buffer.first(_device.channels[^1]);
    }


    public IntPtr? buffer_first_channel(int canal)
    {
        if ((canal > 0) && (canal <= 8))
        {
            return buffer.first(_device.channels[canal - 1]);
        }
        return null;
    }


    public double? scale_channel(int canal)
    {
        if ((canal > 0) && (canal <= 8))
        {
            return Convert.ToDouble(_device.channels[canal - 1].find_attribute("scale").read().Replace('.', ','));
        }
        return null;
    }




    public void LiberarRecursos()
    {
        // Orden crítico: buffer → device → context
        try { buffer?.Dispose(); } catch { /* ignorar errores al liberar */ }
        try { _device = null; } catch { }
        try { _context?.Dispose(); } catch { }

        buffer = null;
        _device = null;
        _context = null;
    }

    public void Dispose() => LiberarRecursos();
}
