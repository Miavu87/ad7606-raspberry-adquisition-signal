# Copyright (C) 2026 JMCC
# SPDX-License-Identifier: GPL-3.0-or-later
#
# Este programa es software libre: puedes redistribuirlo y/o modificarlo
# bajo los términos de la Licencia Pública General de GNU publicada por
# la Free Software Foundation, ya sea la versión 3 o posterior.
# Se distribuye SIN NINGUNA GARANTÍA. Ver <https://www.gnu.org/licenses/>.

"""
Se mostrará la grafica a partir de un archivo que contiene los datos de un evento
Pide el archivo por dialogo
Puede pintar hasta los 8 canales si los tuviera el archivo de eventos
"""

from tkinter import filedialog
import matplotlib.pyplot as plt
import numpy as np
import json
from ClaseConfiguracion import ConfiguracionMedidas

fig = None
ax1 = None
ax2 = None
ruta_capturas = "capturas/"                 #Para configurar donde grabar las capturas

MostrarCanales = [True,True,True,True,True,True,True,True]
TiposLineasCanales = ['.-', '*-', 's-', 'v-', '+-', '^-', '.-', 'v-']
Colores = ['tab:blue', 'tab:orange', 'tab:green', 'tab:red', 'tab:purple', 'tab:brown', 'tab:pink', 'tab:olive']
EtiquetasCanales =['', '','','','','','','']
Configuracion = None

############ LEIDO DEL NPZ  ############
Cola_Medidas = [[], [], [], [], [], [], [], [], []]         # Datos de los muestreos de los canales (nanosegundos , CH1 (en milivoltios), CH2....). Lista de NParray





def CalcularValorCanal(ch, milivoltios):
    """Transforma la tensión medida (en milivoltios) en el valor que se pretende medir. Por ejemplo en amperios o voltios.
    La señal estará centrada en el valor que diga la configuracion dependiendo del tipo de placa"""
    if ch in Configuracion.CanalesIntensidad:
        # Es un canal de intensidad. La transformación depende de la resistencia de shunt, conmutadores, etc....
        valor = round((((milivoltios - Configuracion.tension_central_entrada_ad7606 * 1000) * Configuracion.transformacionTensionReal[ch - 1] / 1000) - Configuracion.OffsetCanales[ch - 1]) / (Configuracion.transformacionTensionIntensidad[ch - 1]), 3)
    else:
        valor = round(((milivoltios - Configuracion.tension_central_entrada_ad7606 * 1000) * Configuracion.transformacionTensionReal[ch - 1] / 1000) - Configuracion.OffsetCanales[ch - 1], 3)
    return valor




 
 
def opcionesgrafico(event):
    """Es la función que ejecuta el escuchador al pulsar una tecla
    mientras se está mostrando el gráfico"""

    global MostrarCanales

    if (event.key == '1'):
        MostrarCanales[0] = not MostrarCanales[0]
        repintar_grafico()
    if (event.key == '2'):
        MostrarCanales[1] = not MostrarCanales[1]
        repintar_grafico()
    if (event.key == '3'):
        MostrarCanales[2] = not MostrarCanales[2]
        repintar_grafico()
    if (event.key == '4'):
        MostrarCanales[3] = not MostrarCanales[3]
        repintar_grafico()
    if (event.key == '5'):
        MostrarCanales[4] = not MostrarCanales[4]
        repintar_grafico()
    elif (event.key == '6'):
        MostrarCanales[5] = not MostrarCanales[5]
        repintar_grafico()
    elif (event.key == '7'):
        MostrarCanales[6] = not MostrarCanales[6]
        repintar_grafico()
    elif (event.key == '8'):
        MostrarCanales[7] = not MostrarCanales[7]
        repintar_grafico()




def resetear_variables():
    global fig
    global ax1
    global MostrarCanales
    global EtiquetasCanales

    fig = None 
    ax1 = None
    MostrarCanales = [1,1,1,1,1,1,1,1]
    EtiquetasCanales =['', '','','','','','','']






def AjustarTiempos(Origen, cola):
    """ Ajusta los tiempos, modificando los tiempos y referenciandolos al valor recibido como Origen.
    Los deja como Microsegundos con precision de nanosegundos"""
    
    # for indice in range(0,len(cola[0])):
    #     cola[0][indice] = round((cola[0][indice] - Origen) / 1000, 3)
    cola[0] = (cola[0] - Origen) / 1000
    np.round(cola[0], 3, out=cola[0])





def transformar_datos_instantaneos():
    """Es la función que desde los datos de la cola, transforma los datos:
        - Dejando los datos diferenciales en su primer canal
        - Transformando los valores a su valor real (los transforma) dependiendo de las constantes de transformación
    """
    global Cola_Medidas
    global Configuracion

    AjustarTiempos(Configuracion.nanos_evento, Cola_Medidas)
    
    for indice in range(0, len(Cola_Medidas[0])):
        for ParDiferencial in Configuracion.CanalesDiferenciales:
            valordiferencial = Cola_Medidas[ParDiferencial[0]][indice] - Cola_Medidas[ParDiferencial[1]][indice]
            valordiferencial = CalcularValorCanal(ParDiferencial[0], valordiferencial)
            Cola_Medidas[ParDiferencial[0]][indice] = valordiferencial
        for canal in Configuracion.Canales:
            # Miro si hay algun canal que no este dentro de los diferenciales y haya que recoger sus datos
            tratarcanalindividual = True
            for ParDiferencial in Configuracion.CanalesDiferenciales:
                # Canales diferenciales
                if canal in ParDiferencial:
                    # EL canal está en algún par diferencia
                    tratarcanalindividual = False
                    break
            if (tratarcanalindividual): Cola_Medidas[canal][indice] = CalcularValorCanal(canal, Cola_Medidas[canal][indice])





def repintar_grafico():
    """ Crear grafico.
    AX1 => eje de valores de intensidad
    AX2 => eje de valores de tensión"""
    global fig
    global ax1
    global ax2
    global EtiquetasCanales
    global Cola_Medidas



    plt.subplot(1, 1, 1)
    plt.sca(ax1)
    plt.cla()
    plt.sca(ax2)
    plt.cla()
    ax1.set_title('Mediciones durante evento de fecha: ' + Configuracion.Fecha_evento + "  (5 seg. antes y 10 seg. despues)")
    ax1.set_xlabel('seg')
    ax1.set_ylabel('Intensidad (Amperios)')
    # ax1.set_ylim(-1, 1)

    ax2.yaxis.set_label_position("right")
    ax2.yaxis.tick_right()
    ax2.set_ylabel('Tensión (Voltios)')
    # ax2.set_ylim(-100, 100)


    # Comienzo a pintar los gráficos
    for ParDiferencial in Configuracion.CanalesDiferenciales:
        if (ParDiferencial[0] in Configuracion.CanalesIntensidad):
            # Es canal de intensidad
            if MostrarCanales[ParDiferencial[0] - 1]:
                ax1.plot(Cola_Medidas[0], Cola_Medidas[ParDiferencial[0]], TiposLineasCanales[ParDiferencial[0]-1], label=EtiquetasCanales[ParDiferencial[0]-1], color=Colores[ParDiferencial[0]-1])
            else:
                ax1.plot(0, 0, TiposLineasCanales[ParDiferencial[0]-1], label=EtiquetasCanales[ParDiferencial[0]-1], color=Colores[ParDiferencial[0]-1])
        else:
            # Canal de tensión
            if MostrarCanales[ParDiferencial[0] - 1]:
                ax2.plot(Cola_Medidas[0], Cola_Medidas[ParDiferencial[0]], TiposLineasCanales[ParDiferencial[0]-1], label=EtiquetasCanales[ParDiferencial[0]-1], color=Colores[ParDiferencial[0]-1])
            else:
                ax2.plot(0, 0, TiposLineasCanales[ParDiferencial[0]-1], label=EtiquetasCanales[ParDiferencial[0]-1], color=Colores[ParDiferencial[0]-1])
    for canal in Configuracion.Canales:
        # Miro si hay algun canal que no este dentro de los diferenciales y haya que recoger sus datos
        tratarcanalindividual = True
        for ParDiferencial in Configuracion.CanalesDiferenciales:
            # Canales diferenciales
            if canal in ParDiferencial:
                # EL canal está en algún par diferencia
                tratarcanalindividual = False
                break
        if (tratarcanalindividual):
            if (canal in Configuracion.CanalesIntensidad):
                # Es canal de intensidad
                if MostrarCanales[canal - 1]:
                    ax1.plot(Cola_Medidas[0], Cola_Medidas[canal], TiposLineasCanales[canal-1], label=EtiquetasCanales[canal-1], color=Colores[canal-1])
                else:
                    ax1.plot(0, 0, TiposLineasCanales[canal-1], label=EtiquetasCanales[canal-1], color=Colores[canal-1])
            else:
                # Canal de tensión
                if MostrarCanales[canal - 1]:
                    ax2.plot(Cola_Medidas[0], Cola_Medidas[canal], TiposLineasCanales[canal-1], label=EtiquetasCanales[canal-1], color=Colores[canal-1])
                else:
                    ax2.plot(0, 0, TiposLineasCanales[canal-1], label=EtiquetasCanales[canal-1], color=Colores[canal-1])
    # plt.grid()
    ax1.legend(loc='upper left')
    ax1.grid(axis='both', color='0.75')
    ax2.legend(loc='upper right')

    # Truco para que las leyendas estén encima de los gráficos
    all_axes = fig.get_axes()
    for axis in all_axes:
        legend = axis.get_legend()
        if legend is not None:
            legend.remove()
            all_axes[-1].add_artist(legend)
    # Truco para que las leyendas estén encima de los gráficos

    #plt.legend()
    # fig.tight_layout()  # otherwise the right y-label is slightly clipped
    fig.canvas.draw()
    
    
    
    
    


def crear_grafico():
    """ Crear grafico.
    AX1 => eje de valores de intensidad
    AX2 => eje de valores de tensión"""
    global fig
    global ax1
    global ax2
    global EtiquetasCanales
    global Cola_Medidas


    #keyboard.hook(opcionesgrafico)
    resetear_variables()
    transformar_datos_instantaneos()

    if (len(Cola_Medidas[0]) > 0):
        # Construyo las etiquetas
        for ParDiferencial in Configuracion.CanalesDiferenciales:
            # Canales diferenciales
            if ParDiferencial[0] in Configuracion.CanalesIntensidad:
                # Es un canal de intensidad.
                texto = str(ParDiferencial[0]) + ': CH(' + str(ParDiferencial[0]) + '-' +  str(ParDiferencial[1]) + ')-(A)'
            else:
                texto = str(ParDiferencial[0]) + ': CH(' + str(ParDiferencial[0]) + '-' +  str(ParDiferencial[1]) + ')-(V)'
            EtiquetasCanales[ParDiferencial[0] - 1] = texto
        for canal in Configuracion.Canales:
            # Miro si hay algun canal que no este dentro de los diferenciales y haya que recoger sus datos
            tratarcanalindividual = True
            for ParDiferencial in Configuracion.CanalesDiferenciales:
                # Canales diferenciales
                if canal in ParDiferencial:
                    # EL canal está en algún par diferencia
                    tratarcanalindividual = False
                    break
            if (tratarcanalindividual):
                texto = str(canal) + ': CH' + str(canal)
                if canal in Configuracion.CanalesIntensidad:
                    # Es un canal de intensidad.
                    texto = str(canal) + ': CH' + str(canal) + '-(A)'
                else:
                    texto = str(canal) + ': CH' + str(canal) + '-(V)'
                EtiquetasCanales[canal - 1] = texto

    fig, ax1 = plt.subplots(1,1)
    ax1.set_title('Mediciones durante evento de fecha: ' + Configuracion.Fecha_evento + "  (5 seg. antes y 10 seg. despues)")
    ax1.set_xlabel('seg')
    ax1.set_ylabel('Intensidad (Amperios)')

    # ax1.set_ylim(-1, 1)

    ax2 = ax1.twinx()
    ax2.yaxis.set_label_position("right")
    ax2.yaxis.tick_right()
    ax2.set_ylabel('Tensión (Voltios)')
    # ax2.set_ylim(-100, 100)


    # Comienzo a pintar los gráficos
    for ParDiferencial in Configuracion.CanalesDiferenciales:
        if (ParDiferencial[0] in Configuracion.CanalesIntensidad):
            # Es canal de intensidad
            ax1.plot(Cola_Medidas[0], Cola_Medidas[ParDiferencial[0]], TiposLineasCanales[ParDiferencial[0]-1], label=EtiquetasCanales[ParDiferencial[0]-1], color=Colores[ParDiferencial[0]-1])
        else:
            ax2.plot(Cola_Medidas[0], Cola_Medidas[ParDiferencial[0]], TiposLineasCanales[ParDiferencial[0]-1], label=EtiquetasCanales[ParDiferencial[0]-1], color=Colores[ParDiferencial[0]-1])
    for canal in Configuracion.Canales:
        # Miro si hay algun canal que no este dentro de los diferenciales y haya que recoger sus datos
        tratarcanalindividual = True
        for ParDiferencial in Configuracion.CanalesDiferenciales:
            # Canales diferenciales
            if canal in ParDiferencial:
                # EL canal está en algún par diferencia
                tratarcanalindividual = False
                break
        if (tratarcanalindividual):
            if (canal in Configuracion.CanalesIntensidad):
                # Es canal de intensidad
                ax1.plot(Cola_Medidas[0], Cola_Medidas[canal], TiposLineasCanales[canal-1], label=EtiquetasCanales[canal-1], color=Colores[canal-1])
            else:
                ax2.plot(Cola_Medidas[0], Cola_Medidas[canal], TiposLineasCanales[canal-1], label=EtiquetasCanales[canal-1], color=Colores[canal-1])

    ax1.legend(loc='upper left')
    ax1.grid(axis='both', color='0.75')
    ax2.legend(loc='upper right')

    # Truco para que las leyendas estén encima de los gráficos
    all_axes = fig.get_axes()
    for axis in all_axes:
        legend = axis.get_legend()
        if legend is not None:
            legend.remove()
            all_axes[-1].add_artist(legend)
    # Truco para que las leyendas estén encima de los gráficos



    #plt.legend()
    fig.canvas.mpl_connect('key_press_event', opcionesgrafico)
    #fig.tight_layout()  # otherwise the right y-label is slightly clipped
    plt.show()




def leer_archivo(archivo):
    """Se importa a una Cola los datos desde un archivo NPZ"""
    global Cola_Medidas

    try:
        lectura_npz = np.load(archivo)
    except:
        print('No se ha podido cargar el archivo. Puede que el tipo sea incorrecto')
    else:
        nombre_archivo_evento = archivo.replace('.npz', '')         # Lo dejo son extensión. Se coloca despues
        Cola_Medidas[0]= lectura_npz['arr_0'] # Timestamp
        Cola_Medidas[1]= lectura_npz['arr_1'] # CH1
        Cola_Medidas[2]= lectura_npz['arr_2'] # CH2
        Cola_Medidas[3]= lectura_npz['arr_3'] # CH3
        Cola_Medidas[4]= lectura_npz['arr_4'] # CH4
        Cola_Medidas[5]= lectura_npz['arr_5'] # CH5
        Cola_Medidas[6]= lectura_npz['arr_6'] # CH6
        Cola_Medidas[7]= lectura_npz['arr_7'] # CH7
        Cola_Medidas[8]= lectura_npz['arr_8'] # CH8

        if ((len(lectura_npz) > 9) and ('configuracion' in lectura_npz)):
            # En el NPZ figura la configuración (grabado con Python)
            conf = lectura_npz['configuracion']                            # CONFIGURACION
            # Configuracion.Cargar_valores_desde_cadena(conf.item())
            Configuracion.Cargar_valores_desde_cadena(conf.tobytes().decode('utf-8'))

            
            
        else:
            # Leo el archivo info
            with open(nombre_archivo_evento + ".info", 'r') as f:
                lineas = f.readlines()
                indice_comienzo = next(i for i, l in enumerate(lineas) if "{" in l)                         # Busco donde comienza el diccionario
                indice_acaba = next(i for i, l in enumerate(lineas) if "}" in l)                            # Busco donde acaba el diccionario 
                contenido_json = "".join(lineas[indice_comienzo:indice_acaba+1]) 
                # Convertimos el string a un diccionario de Python
                config_dict = json.loads(contenido_json)
                Configuracion.Cargar_valores_desde_diccionario(config_dict)





if __name__ == '__main__':
    Configuracion = ConfiguracionMedidas()
    # Mostrar el diálogo para abrir un archivo.
    while True:
        filename = filedialog.askopenfilename(initialdir=ruta_capturas, filetypes = [('Numpy Array (*.npz)','EVENTO*.npz')])
        if len(filename) == 0:
            break
        leer_archivo(filename)
        crear_grafico()
    print ('Se acabó')

