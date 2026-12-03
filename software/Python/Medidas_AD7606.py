# Copyright (C) 2026 JMCC
# SPDX-License-Identifier: GPL-3.0-or-later
#
# Este programa es software libre: puedes redistribuirlo y/o modificarlo
# bajo los términos de la Licencia Pública General de GNU publicada por
# la Free Software Foundation, ya sea la versión 3 o posterior.
# Se distribuye SIN NINGUNA GARANTÍA. Ver <https://www.gnu.org/licenses/>.


"""
PROGRAMA GENERICO PARA MEDIR CON LA TARJETA DISEÑADA POR JMCC Y QUE CONTINE UN ADC AD7606

El muestreo es casi fijo (sin oversampling) en el ad7606 cada aproximadamente 35 microsegundos. Se lee el buffer consecutivamente hasta capturar el tiempo necesario. 
Se concatenan las lecturas del buffer y se tendrán al final tantos valores como el tiempo de captura:

    - Cada segundo se tienen aproximadamente 22000 muestras (1000000 / 45)
    
Detecto que el oversampling no obtiene valores lineales de tiempos entre muestras. Los valores obtenidos aproximadamente son:
    - Oversampling = 1  ===>   tiempo entre muestras = 34 micros   
    - Oversampling = 2  ===>   tiempo entre muestras = 34 micros
    - Oversampling = 4  ===>   tiempo entre muestras = 38 micros
    - Oversampling = 8  ===>   tiempo entre muestras = 45 micros
    - Oversampling = 16  ===>   tiempo entre muestras = 82 micros
    - Oversampling = 32  ===>   tiempo entre muestras = 162 micros
    - Oversampling = 64  ===>   tiempo entre muestras = 305 micros
    
  
El programa principal ejecutará las siguientes tareas de manera simplificada:
    - Creará el objeto ad7606
    - Dado que la señal de entrada puede ser Continua de un valor desconocido inicial, no se puede calibrar la señal.
    - Configurará el ad7606 para calcular el numero de muestras del buffer
	- Durante las medidas irá guardando los datos en un array de medidas FIFO (con los nanosegundos y los valores medidos por ad7606.
    - Si se solicita, iniciará la toma de datos (evento ficticio)
	- Se crea un escuchador de teclado para parar la captura al pulsar la F 

    - En el proceso de medida, se puede obligar a ocurrir un evento (aunque no se haya sobrepasado la tensión) para registro.

En el proceso, el programa controla que haya tensión y si ocurre un evento.
    ESTADO TENSIONES:
        - El programa puede ir grabando los cortes y reposiciones en archivo llamado ESTADO_CANALES-NOMBRE-DADO_FECHA_HORA_DE_INICIO (p.e: ESTADO_CANALES-NOMBRE_14_12_2022_12_4_19.txt)
		- Realizará la comprobacion cada 2 segundos (para no cargar el sistema).
		- Empezará a hacerlo a los 5 segundos de comenzar a medir.
        
    EVENTOS:
        - El programa graba cada evento en un archivo llamado EVENTO-NOMBRE-DADO_FECHA_HORA_DE_INICIO (p.e: EVENTO-NOMBRE_14_12_2022_12_4_19.txt)

Ademas de evento "interno" que podrée Visualizar con un programa de python (Grafico_Archivo_EVENTO.py)

v0.- Versión inicial
v1.- Se crea el archivo de eventos teniendo en cuenta los pares diferenciales. Se crean archivos de eventos en formato TXT
v2.- Se crea el archivo de eventos en formato NPZ. La raspberry tarda casi 1 minuto en generar el archivo de eventos, lo que ocasiona mucho tiempo de parada.
    - Se crea script para crear archivos TXT desde los archivos NPZ de exportación de la cola. Se facilita la visión del evento.
    - Se crea script para ver las grñáficas desde los archivos NPZ y se mantiene el script para ver las gráficas desde archivos TXT
v3.- No me gusta la captura de estado d elos canales. Falla en si pilla en plena transición y se queda a vec3es en estados intermedios
v4.- Versión multiplataforma (Windows y Linux)
v5.- Se incluye posible offset en los canales de entrada
v6.- Se omite que vea posibles eventos en todos los canales. En cuanto detecte uno acaba y saca el texto una vez que ha ocurrido (no mira todos los canales y repite el texto)
v7.- Se cambia el formato del archivo CONFIG.ini . Se introduce el tipo de medida continua
    - Se añade tratamiento de errores al leer del AD7606 (traceback ante excepcion que va al log). Como consecuencia de que a veces me dio error en el SDAV de BVI 
v8.- Se añaden varios parametros de configuracion
    - Se añade la posibilidad de configurar medidas continuas (antes se hacía con script aparte)
    - Se añade que en eventos solo grabe estado de los canales si se ha configurado
v9.-
    - Se añaden más parámetros de configuración y se asimila el script al programa de Windows o Avalonia
    - Se añade la opcion de que el evento pueda ser un trigger. Graba en el postevento hasta que desaparece el evento
    - Se crea una clase para la configuracion de las medidas
V10.-
    - Se mejora tamaño de la muestra pre y post evento tanto en eventos normales como forzados. Cometía errores y dependiendo donde cayera el evento podía haber más tiempo de la cuenta    
"""


# PENDIENTE:
#     - PERIODICIDAD DE LAS MEDIDAS CONTINUAS
#   - en el calculo de rms que compruebe que hay muestras suficientes o recortar el numero de ciclos


import os
if (os.name == 'nt'):                       # WINDOWS
    import msvcrt                           
    import keyboard
elif (os.name == 'posix'):                  # Linux (RPI)   
    import termios
    import sys
    from termios import tcflush, TCIOFLUSH

import atexit
import signal
import time
import readchar
from readchar import key    
import adi                                                    # pip install pylibiio==0.25.0 pyadi-iio==0.0.18
import numpy as np
from datetime import datetime, timedelta
import logging
import zipfile
import traceback
import json
from configparser import ConfigParser
from ClaseConfiguracion import ConfiguracionMedidas


############ CONSTANTES ############
ruta_capturas = "capturas/"                                   # Para configurar donde grabar las capturas
ruta_configuracion = "conf/"
TAMANOBUFFER = 8192;                                          # Tamaño del buffer (número de medidas leidas cada vez) para calibrar
TIEMPO_CALCULO_RMS_MSEG = 100;                                # Tiempo de la señal que se toma para el calculo del RMS. Milisegundos hacia atras
TIEMPO_ANTERIOR_EN_MSEG_MIRAR_VARIACION = 100;                # Cuantos milisegiundos antes miro el estado de la señal para comprobar si ha habido variación
TIMEOUT_LECTURA = 5000;                                       # Tiempo de espera para lectura del dispositivo. Si se supera se lanza excepcion

VERDE = '\033[92m'
AMARILLO = '\033[93m'
BLANCO = '\033[97m'
ROJO = '\033[91m'
RELOJ = ('🕐','🕑','🕒','🕓','🕔','🕕','🕖','🕗','🕘','🕙','🕚','🕛') 


############ CONFIGURACIONES QUE SE LEEN DEL ARCHIVO CONFIG.INI ############
Configuracion = None                                        # Parametros de configuracion de las medidas 


############ VARIABLES GLOBALES ############
Cola_Medidas = [[], [], [], [], [], [], [], [], []]         # Datos de los muestreos de los canales (nanosegundos , CH1 (en milivoltios), CH2....). Lista de NParray 
Configuracion = None                                        # Parametros de configuracion de las medidas 
ad7606 = None                                               # Dispositivo Ad7606
ContinuarCapturando = False
Estado = ''                                                 # EStado del programa puede ser "EVENTO", "MIDIENDO", "FIN-EVENTO"
nombre_para_archivos = ''                                   # Nombre que daré para los archivos creados (se añadirá fecha y otros)
nombre_fichero_estados  = ''                                # Nombre del archivo de eventos
MostrarSigoVivo = True                                      # En el próximo paso por 5 minutos pasaré al log que sigo vivo
Tamanobuffer = 5000                                         # Tamaño del buffer (número de medidas leidas cada vez).    # (22000 = aproximadamente 1 segundo)
                                                            # Para facilitar la limpieza de la cola, necesito  capturar aproximadamente un segundo.
                                                            # Al principio se hace una calibración para calcular cuantas muestras son un segundo, dependiendo de oversamplig y otros factores
ValoresCanales = [None, None, None, None, None, None, None, None]               # Cola con las tensiones de los canales para comprobar si hay variaciones
Escalas_Canales = [None, None, None, None, None, None, None, None]              # Escalas de los canales. Para convertir a voltaje el valor medido
Offset_Canales = [None, None, None, None, None, None, None, None]               # Offset de los canales. Para convertir a voltaje el valor medido
Plataforma = None                                           # Para controlar si es Linux y hacer el programa multiplataforma. Será 'linux' o 'windows'
############




def CalcularValorCanal(ch, milivoltios):
    """Transforma la tensión medida (en milivoltios) en el valor que se pretende medir. Por ejemplo en amperios o voltios.
    La señal estará centrada en el valor que diga la configuracion dependiendo del tipo de placa"""
    if ch in Configuracion.CanalesIntensidad:
        # Es un canal de intensidad. La transformación depende de la resistencia de shunt, conmutadores, etc....
        valor = round((((milivoltios - Configuracion.tension_central_entrada_ad7606 * 1000) * Configuracion.transformacionTensionReal[ch - 1] / 1000) - Configuracion.OffsetCanales[ch - 1]) / (Configuracion.transformacionTensionIntensidad[ch - 1]), 3)
    else:
        valor = round(((milivoltios - Configuracion.tension_central_entrada_ad7606 * 1000) * Configuracion.transformacionTensionReal[ch - 1] / 1000) - Configuracion.OffsetCanales[ch - 1], 3)
    return valor




def CalcularValorCanal_ValoresCentrados(ch, milivoltios):
    """Transforma la tensión medida (en milivoltios) en el valor que se pretende medir. Por ejemplo en amperios o voltios.
    Esta señal esta centrada en 0. Se utiliza al calculaar el RMS del estado de los canales."""
    if ch in Configuracion.CanalesIntensidad:
        # Es un canal de intensidad. La transformación depende de la resistencia de shunt, conmutadores, etc....
        valor = round((((milivoltios) * Configuracion.transformacionTensionReal[ch - 1] / 1000) - Configuracion.OffsetCanales[ch - 1]) / (Configuracion.transformacionTensionIntensidad[ch - 1]), 3)
    else:
        valor = round(((milivoltios) * Configuracion.transformacionTensionReal[ch - 1] / 1000) - Configuracion.OffsetCanales[ch - 1], 3)
    return valor




def CalcularTensionUmbral(ch, umbral):
    """Calcula los umbrales, en milivoltios, de cada canal de acuerdo a lo configurado (por ejemplo en amperios). Para no tener que transformar cada medida, a la hora de calcular
    lo umbrales miro la tensión correspondiente al umbral. Por ejemplo, un amperio puede ser una medida de 2 milivoltios.
    Dado que las medidas del ad7606 me las da en milivoltios, la salida será en milivoltios"""
    if ch in Configuracion.CanalesIntensidad:
        # Es un canal de intensidad. La transformación depende de la resistencia de shunt, conmutadores, etc....
        milivoltios = round((Configuracion.transformacionTensionIntensidad[ch - 1] * umbral + Configuracion.OffsetCanales[ch - 1]) * 1000 / Configuracion.transformacionTensionReal[ch - 1] + Configuracion.tension_central_entrada_ad7606 * 1000, 3)
    else:
        milivoltios = round((umbral + Configuracion.OffsetCanales[ch - 1]) * 1000 / Configuracion.transformacionTensionReal[ch - 1] + Configuracion.tension_central_entrada_ad7606 * 1000, 3)
    return milivoltios






def calcular_rms_ultimos_valores_cola(datos, indice_inicial, canal1, canal2):
    """Calcula el valor RMS de los últimos valores de los datos (con formato de la cola de array de arrays) de la diferencia del canal 1 - canal 2.
    Si canal2 fuera nulo NO se calculará el valor diferencial.
    Se toma la estrategia de medir el valor RMS de los últimos X milisegundos, contados hacia atras desde el indice figurado en el parametro de entrada [indice_inicial]
    """
    numero_ciclos_necesarios = int((TIEMPO_CALCULO_RMS_MSEG / 1000) * Tamanobuffer / Configuracion.SegundosBuffer)
    if datos[canal1].size < numero_ciclos_necesarios:
        return 0
    # rms = np.sqrt(np.mean(datos[canal1][indice_inicial - numero_ciclos_necesarios: indice_inicial]**2))
    if canal2 == None:
        valordiferencial = np.sqrt(np.mean((datos[canal1][indice_inicial - numero_ciclos_necesarios: indice_inicial] - Configuracion.tension_central_entrada_ad7606 * 1000)**2))
    else:
        valordiferencial = np.sqrt(np.mean((datos[canal1][indice_inicial - numero_ciclos_necesarios: indice_inicial] - Configuracion.tension_central_entrada_ad7606 * 1000)**2)) - np.sqrt(np.mean((datos[canal2][indice_inicial - numero_ciclos_necesarios: indice_inicial]- Configuracion.tension_central_entrada_ad7606 * 1000)**2))
    return CalcularValorCanal_ValoresCentrados(canal1, valordiferencial)




 
def configurar_teclado_o_crear_escuchador():
    """ LINUX:Configura la lectura desde teclado para leer posibles teclaas antes de empezar a capturar.
    WINDOWS: Es la función que ejecuta el escuchador al pulsar una tecla mientras se captura. Se cierra el escuchador de teclado al pulsar la F"""
    global old_settings_teclas
    global ContinuarCapturando

    if (Plataforma == 'linux'):
        old_settings_teclas = termios.tcgetattr(sys.stdin)
        new_settings = termios.tcgetattr(sys.stdin)
        new_settings[3] = new_settings[3] & ~(termios.ECHO | termios.ICANON)
        new_settings[6][termios.VMIN] = 0  # cc
        new_settings[6][termios.VTIME] = 0 # cc
        termios.tcsetattr(sys.stdin, termios.TCSADRAIN, new_settings)                          #Se configura teclado para la captura de teclas durante la captura
    elif (Plataforma == 'windows'):
        keyboard.hook(pulsadatecla)                     #Se crea escuchador no bloqueante que acabará si se pulsa la tecla F
    





def restaurar_teclado():
    """ Restaura el estado de la lectura desde el teclado a como estaba antes de empezar a capturar"""
    global old_settings_teclas
    
    termios.tcsetattr(sys.stdin, termios.TCSADRAIN, old_settings_teclas)




def Comprobar_Teclado():
    """LINUX: Es la función que ejecuta para comprobar si se ha pulsado alguna tecla mientras se captura.
    Se cierra informa de acabar de capturar al pulsar la F.
    Aprovecha idea internet para poder leer tecla, sin escuchador (que en Linux obliga a ser Root) y que ademas capture teclas a través de SSH
    """
    global ContinuarCapturando
    
    k = []
    ch = os.read(sys.stdin.fileno(), 1)
    while ch is not None and len(ch) > 0:
        k.append( ord(ch) )
        ch = os.read(sys.stdin.fileno(), 1)

    if len(k) == 1:             # El resto son teclas especiales
        tecla = chr(k[0])
        if (tecla == 'e') or (tecla == 'E'):
            if Configuracion.TipoMedida == 'Eventos':
                if (Estado == 'MIDIENDO'):          # No puedo forzar evento si estoy tratando uno (forzado o real)
                    forzar_evento()
                    logger.debug('Se ha pulsado la tecla E mientras se capturaba. Se forzará un evento')
                    print(ROJO + '\n====> SE HA FORZADO UN EVENTO.' + BLANCO)
                    logger.info (' ******  SE HA FORZADO UN EVENTO  ****** ')
                else:
                    print(ROJO + '     -  No se puede forzar evento porque se está tratando otro.' + BLANCO)
        elif (tecla == 'f') or (tecla == 'F'):
            ContinuarCapturando = False
            restaurar_teclado()




def pulsadatecla(evento):
    """WINDOWS: Es la función que ejecuta el escuchador al pulsar una tecla mientras se captura.
    Se cierra el escuchador de teclado al pulsar la F.
    """
    global ContinuarCapturando

    if (evento.event_type == 'down'):
        if (evento.name == 'e') or (evento.name == 'E'):
            if Configuracion.TipoMedida == 'Eventos':
                if (Estado == 'MIDIENDO'):          # No puedo forzar evento si estoy tratando uno (forzado o real)
                    forzar_evento()
                    logger.debug('Se ha pulsado la tecla E mientras se capturaba. Se forzará un evento')
                    print(ROJO + '\n====> SE HA FORZADO UN EVENTO.' + BLANCO)
                    logger.info (' ******  SE HA FORZADO UN EVENTO  ****** ')
                else:
                    print(ROJO + '     -  No se puede forzar evento porque se está tratando otro.' + BLANCO)
        elif (evento.name == 'f') or (evento.name == 'F'):
            logger.debug('Se ha pulsado la tecla F mientras se capturaba. Se cancelará la captura')
            ContinuarCapturando = False
            keyboard.unhook_all()




def forzar_evento():
    global Estado
    Estado = "EVENTO-FORZADO"
    



def mostrar_senal_vida(texto, inicio):
    """
    Simplemente se muestra una señal de vida en pantalla durante la captura.
    De esta mandera no se dará la sensación de que el sistema esta colgado.
    """
    global MostrarSigoVivo
    
    n_total = len(RELOJ)
    segundos = int((datetime.now() - inicio).total_seconds())
    pos_reloj = segundos % n_total

    mins, segs = divmod(segundos, 60)
    if (mins == 0):
        horas = ''
        mins = ''
        formato = '{:2d}      '.format(segs)
    elif (mins >= 60):
        horas, mins = divmod(mins, 60)
        formato = '{:2d}:{:02d}:{:02d}'.format(horas, mins, segs)
    elif (mins < 60):
        horas = ''
        formato = '{:2d}:{:02d}'.format(mins, segs)
    
    print("\r", end="")
    print(BLANCO + "\033[K   " + RELOJ[pos_reloj] + "️  " + AMARILLO + texto + BLANCO + formato, end="")
    if mins != '': 
        if (segs == 1):
            MostrarSigoVivo = True 
        if (((mins % 5) == 0) and (segs == 0) and MostrarSigoVivo):
            # Señal de vida en el log cada 5 minutos para no cargar de lineas el archivo
            #logger.info('Sigo vivo: ' + texto + "........ " + formato)
            logger.info('Sigo vivo  ==> Tiempo de captura (H:M:S): ' + formato)
            MostrarSigoVivo = False




def tratar_estado_canales_medida_continua(datos):
    """
    Esta funcion será llamada en una medida CONTINUA para comprobar si ha cambiado el estado de valores en los canales.
    Dependiendo de las configuraciones de la medida puede que se trate de calcular el RMS o valores continuos.
    Se comprueba que a veces el estado se queda en las transiciones, por ejemplo en 0,2V cuando está bajando a 0, como despues la variacón es menor
    del umbral, no vuelve a actualizar.
    A partir de la v3, en lugar de comprobar la última medida, comprobará la medida X milisegundos antes de la última. Se presupone que la señal cambia su estado
    antes de medio segundo. Una vez detectada variación X milisegundos antes, el estado tomará el de la última medida. Soy conocedor de que podría caerse
    en problemas similares a lo anterior (v2) si la señal cambia justo en esos últimos X milisegundos. No obstante los errores serán mucho menores.
    
    SOLO CON QUE HAYA CAMBIOS EN UN CANAL TRATARÉ EL CAMBIO DE ESTADO.
    """
    global nombre_fichero_estados
    global Cola_Medidas
    global ValoresCanales
    global Tamanobuffer
    global Configuracion

    Muestraanterior = datos[0].size - int((TIEMPO_ANTERIOR_EN_MSEG_MIRAR_VARIACION / 1000) * Tamanobuffer / Configuracion.SegundosBuffer)
    HayCambios = False
    # if ((len(datos[0]) > Muestraanterior) and (Muestraanterior > 0)):
    if (Muestraanterior > 0):
        # Compruebo que hay variacion en los canales con la medida de hace X milisegundos y que tambien el cambio es real en la última medida
        for ParDiferencial in Configuracion.CanalesDiferenciales:
            if Configuracion.CalcularRMS[ParDiferencial[0] - 1]:
                # Se calcula el RMS. Se calcula el RMS de los ultmos valores de datos
                valordiferencial = calcular_rms_ultimos_valores_cola(datos, Muestraanterior, ParDiferencial[0], ParDiferencial[1])
                valordiferencialultimo = calcular_rms_ultimos_valores_cola(datos, datos[0].size - 1, ParDiferencial[0], ParDiferencial[1])
            else:
                # No se calcula el RMS.
                valordiferencial = datos[ParDiferencial[0]][Muestraanterior] - datos[ParDiferencial[1]][Muestraanterior]
                valordiferencial = CalcularValorCanal(ParDiferencial[0], valordiferencial)
                valordiferencialultimo = datos[ParDiferencial[0]][datos[0].size - 1] - datos[ParDiferencial[1]][datos[0].size - 1]
                valordiferencialultimo = CalcularValorCanal(ParDiferencial[0], valordiferencialultimo)
            if (ValoresCanales[ParDiferencial[0] - 1] == None):
                # Es la primera vez y tengo que ver sí o sí si hay tensión
                HayCambios = True
                break               # Dejo de recorrer los pares diferenciales          
            elif ((abs(valordiferencial - ValoresCanales[ParDiferencial[0] - 1]) > Configuracion.ValoresConsiderarVariacion[ParDiferencial[0] - 1]) and  \
                (abs(valordiferencialultimo - ValoresCanales[ParDiferencial[0] - 1]) > Configuracion.ValoresConsiderarVariacion[ParDiferencial[0] - 1])):
                # La tensión del canal ha variado más del valor configurado
                HayCambios = True
                break               # Dejo de recorrer los pares diferenciales 
        if not HayCambios:
            # REcorro los canales si no se han producido todavía cambios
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
                    if Configuracion.CalcularRMS[canal - 1]:
                        # Se calcula el RMS. Se calcula el RMS de los ultmos valores de datos
                        valor = calcular_rms_ultimos_valores_cola(datos, Muestraanterior, canal, None)
                        valorultimo = calcular_rms_ultimos_valores_cola(datos, datos[0].size - 1, canal, None)
                    else:
                        valor = datos[canal][Muestraanterior]
                        valor = CalcularValorCanal(canal, valor)
                        valorultimo = datos[canal][datos[0].size - 1]
                        valorultimo = CalcularValorCanal(canal, valorultimo)
                    if (ValoresCanales[canal - 1] == None):
                        # Es la primera vez y tengo que ver sí o sí si hay tensión
                        HayCambios = True
                        break               # Dejo de recorrer los canales             
                    elif ((abs(valor - ValoresCanales[canal - 1]) > Configuracion.ValoresConsiderarVariacion[canal - 1]) and  \
                        (abs(valorultimo - ValoresCanales[canal - 1]) > Configuracion.ValoresConsiderarVariacion[canal - 1])):
                        # La tensión del canal ha variado más del coeficiente configurado
                        HayCambios = True
                        break               # Dejo de recorrer los canales 
        # Si hay cambios, actualizo el estado de los canales con el valor de la ÚLTIMA medida
        if HayCambios:
            HayCambios = False
            for ParDiferencial in Configuracion.CanalesDiferenciales:
                if Configuracion.CalcularRMS[ParDiferencial[0] - 1]:
                    # Se calcula el RMS. Se calcula el RMS de los ultmos valores de datos
                    valordiferencial = calcular_rms_ultimos_valores_cola(datos, datos[0].size - 1, ParDiferencial[0], ParDiferencial[1])
                else:
                    # No se calcula el RMS.
                    valordiferencial = datos[ParDiferencial[0]][datos[0].size - 1] - datos[ParDiferencial[1]][datos[0].size - 1]
                    valordiferencial = CalcularValorCanal(ParDiferencial[0], valordiferencial)
                ValoresCanales[ParDiferencial[0] - 1] = valordiferencial
            for canal in Configuracion.Canales:
                # Miro si hay algun canal que no este dentro de los diferenciales
                tratarcanalindividual = True
                for ParDiferencial in Configuracion.CanalesDiferenciales:
                    # Canales diferenciales
                    if canal in ParDiferencial:
                        # EL canal está en algún par diferencia
                        tratarcanalindividual = False
                        break
                if (tratarcanalindividual):
                    if Configuracion.CalcularRMS[canal - 1]:
                        # Se calcula el RMS. Se calcula el RMS de los ultimos valores de datos
                        valor = calcular_rms_ultimos_valores_cola(datos, datos[0].size - 1, canal, None)
                    else:
                        valor = datos[canal][datos[0].size - 1]
                        valor = CalcularValorCanal(canal, valor)
                    ValoresCanales[canal - 1] = valor
            # Ya he actualizado valores de los estados de los canales. Paso los valores a pantalla y archivo
            try: 
                fichero_v = open (nombre_fichero_estados,'a')
            except FileNotFoundError:
                logger.error("*** ERROR EN LA APERTURA DEL ARCHIVO DE ESTADOS DE LOS CANALES")
                # exit
            else:
                #Se ha abierto el archivo. Lo proceso
                ahora = datetime.now()
                cadena = ahora.strftime("%d/%m/%Y-%H:%M:%S").ljust(25)                                      # Columna de la Fecha
                texto = ahora.strftime("%d/%m/%Y-%H:%M:%S").ljust(25)

                # Cadena para el archivo
                for canal in Configuracion.Canales:
                    if not (ValoresCanales[canal - 1] == None):
                        cadena = cadena + ("{:.2f}".format(ValoresCanales[canal - 1]).replace('.',',')).rjust(15)    # Columnas de valores de canales  
                
                # Texto para la pantalla y log
                for ParDiferencial in Configuracion.CanalesDiferenciales:
                    # Canales diferenciales
                    texto = texto + ('CH(' + str(ParDiferencial[0]) + '-' +  str(ParDiferencial[1]) + ')= ' + "{:.2f}".format(ValoresCanales[ParDiferencial[0] - 1]).replace('.',',')).rjust(15)
                    if ParDiferencial[0] in Configuracion.CanalesIntensidad:
                        # Es un canal de intensidad.
                        texto = texto + ' A.'
                    else:
                        texto = texto + ' V.'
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
                        texto = texto + ('CH' + str(canal) + '= ' + "{:.2f}".format(ValoresCanales[canal - 1]).replace('.',',')).rjust(15)
                        if canal in Configuracion.CanalesIntensidad:
                            # Es un canal de intensidad.
                            texto = texto + ' A.'
                        else:
                            texto = texto + ' V.'

                logger.info('Detectado cambio en los valores de los canales: ' + texto)
                print(ROJO + '\n Detectado cambio en los valores de los canales: ' + texto + BLANCO)
                fichero_v.write(cadena + '\n')  
                #exportar_cola()   
                if not(fichero_v.closed):
                    fichero_v.close() 
    else:
        print("No hay valores sufidcientes en los datos para calcular los valores de los canales (RMS o instantaneos)")



def tratar_estado_canales():
    """
    Esta funcion será llamada en una medida EVENTOS para comprobar si ha cambiado el estado de valores en los canales. Será llamada cada 2 segundos.
    Dependiendo de las configuraciones de la medida puede que se trate de calcular el RMS o valores continuos.
    Se comprueba que a veces el estado se queda en las transiciones, por ejemplo en 0,2V cuando está bajando a 0, como despues la variacón es menor
    del umbral, no vuelve a actualizar.
    A partir de la v3, en lugar de comprobar la última medida, comprobará la medida X milisegundos antes de la última. Se presupone que la señal cambia su estado
    antes de medio segundo. Una vez detectada variación X milisegundos antes, el estado tomará el de la última medida. Soy conocedor de que podría caerse
    en problemas similares a lo anterior (v2) si la señal cambia justo en esos últimos X milisegundos. No obstante los errores serán mucho menores.
    
    SOLO CON QUE HAYA CAMBIOS EN UN CANAL TRATARÉ EL CAMBIO DE ESTADO.
    POR LIMPIEZA DEL PROCESO, SOLO ACTUALIZO EL ESTADO DE LOS CANALES SI NO ESTÁ DURANTE UN EVENTO. Para evitar ruido en los mensajes.
    """
    global nombre_fichero_estados
    global Cola_Medidas
    global ValoresCanales
    global Tamanobuffer
    global Configuracion
    
    if (Estado == "MIDIENDO"):
        Muestraanterior = Cola_Medidas[0].size - int((TIEMPO_ANTERIOR_EN_MSEG_MIRAR_VARIACION / 1000) * Tamanobuffer / Configuracion.SegundosBuffer)
        HayCambios = False
        # if ((len(Cola_Medidas[0]) > Muestraanterior) and (Muestraanterior > 0)):
        if (Muestraanterior > 0):
            # Compruebo que hay variacion en los canales con la medida de hace X milisegundos y que tambien el cambio es real en la última medida
            for ParDiferencial in Configuracion.CanalesDiferenciales:
                if Configuracion.CalcularRMS[ParDiferencial[0] - 1]:
                    # Se calcula el RMS. Se calcula el RMS de los ultmos valores de datos
                    valordiferencial = calcular_rms_ultimos_valores_cola(Cola_Medidas, Muestraanterior, ParDiferencial[0], ParDiferencial[1])
                    valordiferencialultimo = calcular_rms_ultimos_valores_cola(Cola_Medidas, Cola_Medidas[0].size - 1, ParDiferencial[0], ParDiferencial[1])
                else:
                    # No se calcula el RMS.
                    valordiferencial = Cola_Medidas[ParDiferencial[0]][Muestraanterior] - Cola_Medidas[ParDiferencial[1]][Muestraanterior]
                    valordiferencial = CalcularValorCanal(ParDiferencial[0], valordiferencial)
                    valordiferencialultimo = Cola_Medidas[ParDiferencial[0]][Cola_Medidas[0].size - 1] - Cola_Medidas[ParDiferencial[1]][Cola_Medidas[0].size - 1]
                    valordiferencialultimo = CalcularValorCanal(ParDiferencial[0], valordiferencialultimo)
                if (ValoresCanales[ParDiferencial[0] - 1] == None):
                    # Es la primera vez y tengo que ver sí o sí si hay tensión
                    HayCambios = True
                    break               # Dejo de recorrer los pares diferenciales          
                elif ((abs(valordiferencial - ValoresCanales[ParDiferencial[0] - 1]) > Configuracion.ValoresConsiderarVariacion[ParDiferencial[0] - 1]) and  \
                    (abs(valordiferencialultimo - ValoresCanales[ParDiferencial[0] - 1]) > Configuracion.ValoresConsiderarVariacion[ParDiferencial[0] - 1])):
                    # La tensión del canal ha variado más del valor configurado
                    HayCambios = True
                    break               # Dejo de recorrer los pares diferenciales 
            if not HayCambios:
                # REcorro los canales si no se han producido todavía cambios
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
                        if Configuracion.CalcularRMS[canal - 1]:
                            # Se calcula el RMS. Se calcula el RMS de los ultmos valores de datos
                            valor = calcular_rms_ultimos_valores_cola(Cola_Medidas, Muestraanterior, canal, None)
                            valorultimo = calcular_rms_ultimos_valores_cola(Cola_Medidas, Cola_Medidas[0].size - 1, canal, None)
                        else:
                            valor = Cola_Medidas[canal][Muestraanterior]
                            valor = CalcularValorCanal(canal, valor)
                            valorultimo = Cola_Medidas[canal][Cola_Medidas[0].size - 1]
                            valorultimo = CalcularValorCanal(canal, valorultimo)
                        if (ValoresCanales[canal - 1] == None):
                            # Es la primera vez y tengo que ver sí o sí si hay tensión
                            HayCambios = True
                            break               # Dejo de recorrer los canales             
                        elif ((abs(valor - ValoresCanales[canal - 1]) > Configuracion.ValoresConsiderarVariacion[canal - 1]) and  \
                            (abs(valorultimo - ValoresCanales[canal - 1]) > Configuracion.ValoresConsiderarVariacion[canal - 1])):
                            # La tensión del canal ha variado más del coeficiente configurado
                            HayCambios = True
                            break               # Dejo de recorrer los canales 
            # Si hay cambios, actualizo el estado de los canales con el valor de la ÚLTIMA medida
            if HayCambios:
                HayCambios = False
                for ParDiferencial in Configuracion.CanalesDiferenciales:
                    if Configuracion.CalcularRMS[ParDiferencial[0] - 1]:
                        # Se calcula el RMS. Se calcula el RMS de los ultmos valores de datos
                        valordiferencial = calcular_rms_ultimos_valores_cola(Cola_Medidas, Cola_Medidas[0].size - 1, ParDiferencial[0], ParDiferencial[1])
                    else:
                        # No se calcula el RMS.
                        valordiferencial = Cola_Medidas[ParDiferencial[0]][Cola_Medidas[0].size - 1] - Cola_Medidas[ParDiferencial[1]][Cola_Medidas[0].size - 1]
                        valordiferencial = CalcularValorCanal(ParDiferencial[0], valordiferencial)
                    ValoresCanales[ParDiferencial[0] - 1] = valordiferencial
                for canal in Configuracion.Canales:
                    # Miro si hay algun canal que no este dentro de los diferenciales
                    tratarcanalindividual = True
                    for ParDiferencial in Configuracion.CanalesDiferenciales:
                        # Canales diferenciales
                        if canal in ParDiferencial:
                            # EL canal está en algún par diferencia
                            tratarcanalindividual = False
                            break
                    if (tratarcanalindividual):
                        if Configuracion.CalcularRMS[canal - 1]:
                            # Se calcula el RMS. Se calcula el RMS de los ultimos valores de datos
                            valor = calcular_rms_ultimos_valores_cola(Cola_Medidas, Cola_Medidas[0].size - 1, canal, None)
                        else:
                            valor = Cola_Medidas[canal][Cola_Medidas[0].size - 1]
                            valor = CalcularValorCanal(canal, valor)
                        ValoresCanales[canal - 1] = valor
                # Ya he actualizado valores de los estados de los canales. Paso los valores a pantalla y archivo
                try: 
                    fichero_v = open (nombre_fichero_estados,'a')
                except FileNotFoundError:
                    logger.error("*** ERROR EN LA APERTURA DEL ARCHIVO DE ESTADOS DE LOS CANALES")
                    # exit
                else:
                    #Se ha abierto el archivo. Lo proceso
                    ahora = datetime.now()
                    cadena = ahora.strftime("%d/%m/%Y-%H:%M:%S").ljust(25)                                      # Columna de la Fecha
                    texto = ahora.strftime("%d/%m/%Y-%H:%M:%S").ljust(25)

                    # Cadena para el archivo
                    for canal in Configuracion.Canales:
                        if not (ValoresCanales[canal - 1] == None):
                            cadena = cadena + ("{:.2f}".format(ValoresCanales[canal - 1]).replace('.',',')).rjust(15)    # Columnas de valores de canales  
                    
                    # Texto para la pantalla y log
                    for ParDiferencial in Configuracion.CanalesDiferenciales:
                        # Canales diferenciales
                        texto = texto + ('CH(' + str(ParDiferencial[0]) + '-' +  str(ParDiferencial[1]) + ')= ' + "{:.2f}".format(ValoresCanales[ParDiferencial[0] - 1]).replace('.',',')).rjust(15)
                        if ParDiferencial[0] in Configuracion.CanalesIntensidad:
                            # Es un canal de intensidad.
                            texto = texto + ' A.'
                        else:
                            texto = texto + ' V.'                    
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
                            texto = texto + ('CH' + str(canal) + '= ' + "{:.2f}".format(ValoresCanales[canal - 1]).replace('.',',')).rjust(15)
                            if canal in Configuracion.CanalesIntensidad:
                                # Es un canal de intensidad.
                                texto = texto + ' A.'
                            else:
                                texto = texto + ' V.'
                    
                    logger.info('Detectado cambio en el estado de los canales: ' + texto)
                    print(ROJO + '\n Detectado cambio en el estado de los canales: ' + texto + BLANCO)
                    fichero_v.write(cadena + '\n')  
                    #exportar_cola()   
                    if not(fichero_v.closed):
                        fichero_v.close() 





def comprimir_archivos_evento(ficheros): 
    """ Se recibe un array con los archivos a comprimir. Por problema de espacio en el dispositivo puede ser interesante comprimir el archivo txt generado en el evento.
        Posteriormente, borra el archivo .txt para liberar espacio
        """
    archivo_zip = zipfile.ZipFile(ficheros[0].replace('.txt', '.zip'), 'w')
    for fichero in ficheros:
        archivo_zip.write(fichero, os.path.split(fichero)[1], compress_type=zipfile.ZIP_DEFLATED)
        os.remove(fichero)
    archivo_zip.close()




def Exportar_Evento_NPZ():
    """
    Función que una vez finalizada la medida de un evento (Pre y post) y con los datos en la Cola, los traslada a un archivo de NumpyArray (NPZ).
    Se toma esta decisión porque, ante el gran volumen de datos, la Raspberry tarda del orden de 1 minuto en crear los archivos TXT.
    De la cola actual, se añade un elemento para almacenar la fecha del evento.
    """
    global Cola_Medidas
    global Configuracion
    
    logger.debug('\t\tSe inicia el modulo Exportar_Evento_NPZ')

    # Se crea el archivo de evento. Tendrá en cuenta los pares diferenciales
    ahora = datetime.now() - timedelta(microseconds=Configuracion.TiempoCapturaPostEventos)
    Configuracion.Fecha_evento = ahora.strftime("%d/%m/%Y %H:%M:%S")
    nombre_fichero_evento = ruta_capturas + 'EVENTO-' + nombre_para_archivos + '_' + ahora.strftime("%d_%m_%Y_%H_%M_%S") + '.npz'
    logger.info ("\t\tSe guardará el EVENTO en el archivo: " + nombre_fichero_evento)

    # Creo la configuracion. PAra poder salvarlo debe ser un nparray. Para que se pueda construir, todos los elementos deben ser cadenas
    # cadena_configuracion = np.array(['EVENTO', ahora.strftime("%d/%m/%Y %H:%M:%S"), str(Configuracion.Canales), str(Configuracion.CanalesDiferenciales), str(Configuracion.CanalesIntensidad), str(Configuracion.OffsetCanales),str(Configuracion.transformacionTensionIntensidad), str(Configuracion.transformacionTensionReal), str(Configuracion.nanos_evento)])
    cadena_configuracion = Configuracion.ExportarValores_cadena()
    cadena_configuracion_bytes = np.frombuffer(cadena_configuracion.encode('utf-8'), dtype='uint8')
    try:
        logger.debug('\t\tSe intenta guardar el archivo del evento')
        # Salvo los Numpy arrays
        np.savez(nombre_fichero_evento, Cola_Medidas[0], Cola_Medidas[1], Cola_Medidas[2], \
                            Cola_Medidas[3], Cola_Medidas[4], Cola_Medidas[5], Cola_Medidas[6], \
                            Cola_Medidas[7],Cola_Medidas[8], configuracion=cadena_configuracion_bytes)
        
    except FileNotFoundError:
        logger.error("********** ERROR EN LA CREACIÓN DEL ARCHIVO DEL EVENTO")
        print("********** ERROR EN LA CREACIÓN DEL ARCHIVO DEL EVENTO")
        #exit
    else:
        logger.info("\t\tArchivo de eventos creado: " + nombre_fichero_evento)
        print ("\tArchivo de eventos creado: " + nombre_fichero_evento)  


    # Por si acaso se quiere ver el evento desde algun sistema que no lea capaz de leer la configuración en el NPZ se crea un archivo de información
    nombre_fichero_evento =  ruta_capturas + 'EVENTO-' + nombre_para_archivos + '_' + ahora.strftime("%d_%m_%Y_%H_%M_%S") + '.info'
    try: 
        with open(nombre_fichero_evento, 'w') as fichero_ev:
            fichero_ev.write('EVENTO\n')
            fichero_ev.write(ahora.strftime("%d/%m/%Y %H:%M:%S") + "\n")
            fichero_ev.write("CONFIGURACION" + "\n")
            diccionario = Configuracion.ExportarValores_diccionario()
            cadena = json.dumps(diccionario, indent=4)
            fichero_ev.write(cadena + "\n")

    except FileNotFoundError:
        logger.error("********** ERROR EN LA CREACIÓN DEL ARCHIVO DEL EVENTO")
        print("********** ERROR EN LA CREACIÓN DEL ARCHIVO DE INFORMACIÓN DEL EVENTO")
    else:
        logger.info("\t\tArchivo de información del evento creado: " + nombre_fichero_evento)
        print ("\tArchivo de información del evento creado: " + nombre_fichero_evento)  








def Resetear_Cola():
    """ Se reesetea la cola limpiando todos los datos. Suele pasar despues de haber exportado un evento"""
    global Cola_Medidas
    
    Cola_Medidas[0] = np.delete(Cola_Medidas[0], np.s_[::1],axis= 0)
    for pos in range (0, len(Configuracion.Canales)):
            indice_canal = Configuracion.Canales[pos]
            Cola_Medidas[indice_canal] = np.delete(Cola_Medidas[indice_canal], np.s_[::1],axis= 0)




def SeSobrepasanUmbrales(Datos):
    """ Analiza si en los datos recibidos se sobrepasan los umbrales y por lo tanto se despierta un evento."""
    global Configuracion
    
    SehaSobrepasadoUmbral = False

    # Se empiezan tratando los pares diferenciales
    for ParDiferencial in Configuracion.CanalesDiferenciales:
        UmbralSuperior = CalcularTensionUmbral (ParDiferencial[0], Configuracion.UmbralesEventos[ParDiferencial[0] - 1])
        UmbralInferior = CalcularTensionUmbral (ParDiferencial[0], (-1) * Configuracion.UmbralesEventos[ParDiferencial[0] - 1])
        for indice in range(0, Datos[0].size):
            valordiferencial = Datos[ParDiferencial[0]][indice] - Datos[ParDiferencial[1]][indice]
            if ((valordiferencial > UmbralSuperior) or (valordiferencial < UmbralInferior)):
                # El par diferencial y la medida analizada sobrepasa su umbral de valor instantaneo
                SehaSobrepasadoUmbral = True
                Configuracion.nanos_evento = Datos[0][indice]                     # Timestampo de esa medida
                print('')
                print(ROJO + '\n====> DETECTADO EVENTO POR SOBREPASAR EL VALOR INSTANTANEO' + BLANCO)
                logger.info (' ******  DETECTADO EVENTO POR SOBREPASAR EL VALOR INSTANTANEO  ****** ')
                cadena = '\tValores INSTANTANEOS de los canales en el momento del evento: '
                for ch in Configuracion.Canales:  
                    cadena = cadena + 'CH' + str(ch) + ' = ' + "{:7.3f}".format(CalcularValorCanal(ch, Datos[ch][indice])).replace('.',',') + '      '
                print (cadena)
                logger.info ('\t\t' + cadena)
                
                print('')
                print ('\tCANAL DIFERENCIAL QUE OCASIONA EL EVENTO = (' + str(ParDiferencial[0]) + '-' + str(ParDiferencial[1]) + ')')
                logger.info ('\t\tCANAL DIFERENCIAL QUE OCASIONA EL EVENTO = (' + str(ParDiferencial[0]) + '-' + str(ParDiferencial[1]) + ')')
                cadena = '\tValor medido en el canal diferencial = ' + str(CalcularValorCanal(ParDiferencial[0], valordiferencial))
                if ParDiferencial[0] in Configuracion.CanalesIntensidad:
                    # Es un canal de intensidad.
                    cadena = cadena + ' A.'
                else:
                    cadena = cadena + ' V.'
                logger.info ('\t\t' + cadena)    
                print (cadena)
                break                   # No se recorre más el buffer. A la primera aparición se declara evento
        
        if SehaSobrepasadoUmbral:
            # Si surge un evento, no recorrer más los canales diferenciales. Si se quiere mensaje para cada par que puede ocasionar
            # un evento debe desaparecer este bloque, asi mostraría mensaje para cada par diferencial
            break
            
    # Trato los canales que son individuales, si los hay, si todavia no se han sobrepasado los umbrales
    if not SehaSobrepasadoUmbral:
        for canal in Configuracion.Canales:
            # Miro si hay algun canal que no este dentro de los pares diferenciales
            tratarcanalindividual = True
            for ParDiferencial in Configuracion.CanalesDiferenciales:
                # Canales diferenciales
                if canal in ParDiferencial:
                    # EL canal está en algún par diferencia
                    tratarcanalindividual = False
                    break
            if (tratarcanalindividual): 
                # Este canal es individual y no está en ningún par diferencial
                UmbralSuperior = CalcularTensionUmbral (canal, Configuracion.UmbralesEventos[canal - 1])
                UmbralInferior = CalcularTensionUmbral (canal, (-1) * Configuracion.UmbralesEventos[canal - 1])
                # Recorro las medidas del canal
                for indice in range(0, Datos[0].size):
                    if ((Datos[canal][indice] > UmbralSuperior) or (Datos[canal][indice] < UmbralInferior)):
                        # El canal analizado y la medida analizada sobrepasa su umbral de valor instantaneo
                        SehaSobrepasadoUmbral = True
                        Configuracion.nanos_evento = Datos[0][indice]                     # Timestampo de esa medida
                        print('')
                        print(ROJO + '\n====> DETECTADO EVENTO POR SOBREPASAR EL VALOR INSTANTANEO' + BLANCO)
                        logger.info (' ******  DETECTADO EVENTO POR SOBREPASAR EL VALOR INSTANTANEO  ****** ')
                        cadena = '\tValores INSTANTANEOS de los canales en el momento del evento: '
                        for ch in Configuracion.Canales:  
                            cadena = cadena + 'CH' + str(ch) + ' = ' + "{:7.3f}".format(CalcularValorCanal(ch, Datos[ch][indice])).replace('.',',') + '      '
                        print (cadena)
                        logger.info ('\t\t' + cadena)
                        
                        print('')
                        print ('\tCANAL QUE OCASIONA EL EVENTO = ' + str(canal))
                        logger.info ('\t\tCANAL QUE OCASIONA EL EVENTO = ' + str(canal))
                        cadena = '\tValor medido en el canal = ' + str(CalcularValorCanal(canal, Datos[canal][indice]))
                        if canal in Configuracion.CanalesIntensidad:
                            # Es un canal de intensidad.
                            cadena = cadena + ' A.'
                        else:
                            cadena = cadena + ' V.'
                        print (cadena)
                        logger.info ('\t\t' + cadena)
                        break
            if SehaSobrepasadoUmbral:
                # Si surge un evento, no recorrer más los canales. Si se quiere mensaje para cada canal que puede ocasionar
                # un evento debe desaparecer este bloque, asi mostraría mensaje para cada canal.
                break
    return SehaSobrepasadoUmbral





def HaCesadoEvento():
    """ Comprueba que las señales no estan en evento porque no sobrepasan los umbrales
    Se utiliza cuando se usa una señal de trigger. Asi, acaba de grabar cuando cesa el evento
    Se mira que cese el evento desde el momento de producirse (nanos_evento)"""

    # Leo los nanosegundos con los que comienza el buffer. Ultima medida
    HayEvento = False
    indiceComienzoUltimaMedida = Cola_Medidas[0].count - Tamanobuffer               # A partir de aqui serán datos de la ultima medida, donde mirare si se sigue en evento

    # Se empiezan tratando los pares diferenciales
    for ParDiferencial in Configuracion.CanalesDiferenciales:
        UmbralSuperior = CalcularTensionUmbral (ParDiferencial[0], Configuracion.UmbralesEventos[ParDiferencial[0] - 1])
        UmbralInferior = CalcularTensionUmbral (ParDiferencial[0], (-1) * Configuracion.UmbralesEventos[ParDiferencial[0] - 1])
        # # Convertimos a arrays de numpy para operar directamente
        # lista_a = np.array(Cola_Medidas[ParDiferencial[0]])
        # lista_b = np.array(Cola_Medidas[ParDiferencial[1]])
        # valores_diferenciales = lista_a - lista_b
        valores_diferenciales = Cola_Medidas[ParDiferencial[0]] - Cola_Medidas[ParDiferencial[0]]

        segmento = valores_diferenciales[indiceComienzoUltimaMedida + 1:]

        if segmento.size > 0:
            max = segmento.max()
            min = segmento.min()
        
            if ((max > UmbralSuperior) or (min < UmbralInferior)):
                    # El par diferencial de la medida analizada sobrepasa su umbral de valor instantaneo
                    HayEvento = True
                    break
            if (not HayEvento):
                # Si surge un evento, no recorrer más los canales diferenciales. Si se quiere mensaje para cada par que puede ocasionar
                # un evento debe desaparecer este bloque, asi mostraría mensaje para cada par diferencial
                break
                
  
    # Trato los canales que son individuales, si los hay, si todavia no se han sobrepasado los umbrales
    if not HayEvento:
        for canal in Configuracion.Canales:
            # Miro si hay algun canal que no este dentro de los pares diferenciales
            tratarcanalindividual = True
            for ParDiferencial in Configuracion.CanalesDiferenciales:
                # Canales diferenciales
                if canal in ParDiferencial:
                    # EL canal está en algún par diferencia
                    tratarcanalindividual = False
                    break
            if (tratarcanalindividual): 
                # Este canal es individual y no está en ningún par diferencial
                UmbralSuperior = CalcularTensionUmbral (canal, Configuracion.UmbralesEventos[canal - 1])
                UmbralInferior = CalcularTensionUmbral (canal, (-1) * Configuracion.UmbralesEventos[canal - 1])
                lista_a = np.array(Cola_Medidas[canal])
                segmento = lista_a[indiceComienzoUltimaMedida + 1:]
                 
                if segmento.size > 0:
                    max = segmento.max()
                    min = segmento.min()
                    if ((max > UmbralSuperior) or (min < UmbralInferior)):
                            # El par diferencial de la medida analizada sobrepasa su umbral de valor instantaneo
                            HayEvento = True
                            break
                    if (HayEvento):
                        # Si surge un evento, no recorrer más los canales diferenciales. Si se quiere mensaje para cada par que puede ocasionar
                        # un evento debe desaparecer este bloque, asi mostraría mensaje para cada par diferencial
                        break
    return HayEvento
                 





def Analizar_Medida(Datos):
    """Con las medidas recibidas puede que se dispare la ocurrencia de un evento, además alimentará y controlará la cola. 
    """
    global Estado
    global Cola_Medidas
    global Configuracion

    # De momento es el esqueleto y todavía no hace casi nada 

    # Incremento la cola con los datos recibidos
    Cola_Medidas[0] = np.concatenate((Cola_Medidas[0], Datos[0]))
    for canal in Configuracion.Canales:
        Cola_Medidas[canal] = np.concatenate((Cola_Medidas[canal], Datos[canal]))
    
    if (Estado == "EVENTO-FORZADO"): 
        # Se ha forzado un evento, simplemente recojo los nanoegundos a los que ocurre (final de la cola) y cambio estado
        Configuracion.nanos_evento = Cola_Medidas[0][len(Cola_Medidas[0]) - 1]
        Estado = "EVENTO"
        # Puede que tenga en la cola mas datos de los necesarios, por haber datos antiguos (mayor de TiempoCapturaEventos). Limpio los elementos antiguos
        if (Cola_Medidas[0].size > 0):
            # Si estoy iniciando un evento borraré los datos antiguos (mayor de TiempoCapturaEventos) tomando como ultimo la ocurrencia del evento
            UltimoNanosegundo = Configuracion.nanos_evento
            
            i = 0
            while (Cola_Medidas[0][i] < (UltimoNanosegundo - Configuracion.TiempoCapturaEventos * 1000)):
                i += 1
            # Salgo con la i indicando el primer elemento que permanece
            if (i > 0):
                Cola_Medidas[0] = np.delete(Cola_Medidas[0], np.s_[:i],axis= 0)
                for canal in Configuracion.Canales:
                    Cola_Medidas[canal] = np.delete(Cola_Medidas[canal], np.s_[:i],axis= 0)

    if (Estado == "EVENTO"): 
        if (Configuracion.TiempoCapturaPostEventos > 0):
            # Se ha especificado tiempo Post Evento => Grabo un tiempo fijo despues del evento
            # Analizo si he llenado la cola con Evento y PostEvento        
            if (Cola_Medidas[0][Cola_Medidas[0].size - 1] >= (Cola_Medidas[0][0] + (Configuracion.TiempoCapturaEventos + Configuracion.TiempoCapturaPostEventos) * 1000)):
                #Se ha completado la cola. Puede que haya mas datos de la cuenta. Se podría limpiar la Cola
                print (VERDE + "\n====> FIN DEL EVENTO." + BLANCO) 
                Exportar_Evento_NPZ()
                #Vaciar la cola y cambiar estado
                Resetear_Cola()
                Estado = "MIDIENDO"
        else:
            # Tiempo Post Evento es 0 => Grabo hasta que cese el evento (trigger)
            if (HaCesadoEvento()):
                # Ha cesado el evento (señal de trigger)
                print (VERDE + "\n====> FIN DEL EVENTO (HA CESADO EL EVENTO)." + BLANCO) 
                Exportar_Evento_NPZ()
                # Vaciar la cola y cambiar estado
                Resetear_Cola()
                Estado = "MIDIENDO"
                
    if (Estado == "MIDIENDO"):
        # Compruebo si en los datos recibidos hay umbral. en ese caso se toman los micros
        if SeSobrepasanUmbrales(Datos):             
                    Estado = "EVENTO"
        
        # Puede que tenga en la cola mas datos de los necesarios, por haber datos antiguos (mayor de TiempoCapturaEventos). Limpio los elementos antiguos
        if (Cola_Medidas[0].size > 0):
            if Estado == "EVENTO":
                # Si estoy iniciando un evento borraré los datos antiguos (mayor de TiempoCapturaEventos) tomando como ultimo la ocurrencia del evento
                UltimoNanosegundo = Configuracion.nanos_evento
            else:
                # Si no estoy en evento borraré los datos antiguos (mayor de TiempoCapturaEventos) 
                UltimoNanosegundo = Cola_Medidas[0][Cola_Medidas[0].size - 1]
            
            i = 0
            while (Cola_Medidas[0][i] < (UltimoNanosegundo - Configuracion.TiempoCapturaEventos * 1000)):
                i += 1
            # Salgo con la i indicando el primer elemento que permanece
            if (i > 0):
                Cola_Medidas[0] = np.delete(Cola_Medidas[0], np.s_[:i],axis= 0)
                for canal in Configuracion.Canales:
                    Cola_Medidas[canal] = np.delete(Cola_Medidas[canal], np.s_[:i],axis= 0)
        






def reinicializar_iio(tipo_error="¿Tipo?"):
    """ Reinicio sistema iio (buffer, dispositivo, etc) 
    Se debe realiza esta accion en el caso de algunos errores de lectura, intentando recuperar la lectura"""
    global ad7606
    global Configuracion
    global Tamanobuffer
    
    # Destruir objeto para liberar el buffer DMA
    try:
        logger.debug(f"ERROR de {tipo_error} -> Destruyendo el buffer")
        ad7606.rx_destroy_buffer()
        logger.debug(f"ERROR de {tipo_error} -> Borrando el dispositivo ad7606")
        del ad7606
    except Exception:
        pass
    ad7606 = None

    # Esperar a que el kernel libere el DMA
    time.sleep(0.100)

    logger.debug(f"ERROR de {tipo_error} -> Reinicializando el dispositivo")
    dispositivo = None
    INTENTOS = 5
    num_intento = 1
    retraso_base = 300
    ha_habido_errores = True
    forzar_reset_buffer(0)
    while (ha_habido_errores):
        print(f"Reinicializando dispositivo ad7606 tras error (Intento {num_intento} / {INTENTOS}) ........ ")
        retraso_a_aplicar = retraso_base * num_intento
        try:
            dispositivo = adi.ad7606(uri=Configuracion.uri, device_name="ad7606-8")
            sc = dispositivo.scale_available
            dispositivo.channel[7].scale = sc[-1]                                    # Poner la escala mayor ( ad7606.channel[ad_channel].scale = "0.30")
            dispositivo.rx_output_type = "SI"
            dispositivo._ctx.set_timeout(TIMEOUT_LECTURA)
            dispositivo.oversampling_ratio = Configuracion.Oversampling
            dispositivo.rx_buffer_size = Tamanobuffer
            ha_habido_errores = False
        except Exception as e:
            num_intento += 1
            ha_habido_errores = True
            time.sleep(retraso_a_aplicar / 1000)
            if (num_intento > INTENTOS):
                print(f"[IIO] No ha sido posible la reinicialización de ad7606 tras {INTENTOS} reintentos.")
                logger.info(f"[IIO] No ha sido posible la reinicialización de ad7606 tras {INTENTOS} reintentos.")
                raise Exception(f"[IIO] No ha sido posible la reinicialización de ad7606.")
    logger.debug('Se ha conseguido la reinicialización del dispositivo ad7606')
    return dispositivo
        





def lectura_segura_rx():
    """Se ha detectado que la lectura de datos con rx() de la librería se bloquea y da error en el caso de ejecuciones largas.
    Al tener establecido [ad7606.rx_output_type = "SI"] en cada lectura rx() hace una lectura, despues lee las escalas de cada canal y los offset de cada canal.
    En ocasiones las lecturas de las escalas y de los offset devuelve una cadena de longitud cero (error de la libreria) y por lo tanto salta excepcion por no poder calcular los voltajes de cada canal.
    Para evitar este error, se realiza la conversión manualmente, sin leer en cada lectura los valores de escala y offset dado que son valores que no cambian en cada lectura.
    
    Tambien añado tratamiento de timeout, porque en ocasiones, en tiradas largas se cae en error continuo de timeout y iio_info ya va lento
    """
    global ad7606, Escalas_Canales, Offset_Canales
    max_intentos = 5
    vida_extra = False
    intento = 0
    
    while (intento < max_intentos) or vida_extra:
    # for intento in range(max_intentos):
        intento += 1
        try:
            # Llamamos directamente al método que extrae los datos del buffer.
            # ESta es una funcion muy similar a rx() y hereda casi todo el código de esta. en lugar de leer cada vez los valores de escalas y ofset, tomo los valores que se
            # determinaron en la configuracion en las variables Escalas_Canales y Offset_canales 
            # Nos saltamos por completo la lógica de rx() y quitamos la parte de leer las escalas y los offset 
            datos = ad7606._rx_buffered_data()
            if datos is None or len(datos) == 0:
                return None

            if ad7606.rx_output_type == "SI":
                datos = datos if isinstance(datos, list) else [datos]
                for i in range(1, len(datos)):
                    datos[i] = Escalas_Canales[i-1] * (datos[i] + Offset_Canales[i-1])
                # datos = [Escalas_Canales[i-1] * (datos[i] + Offset_Canales[i-1]) for i in range(1,len(datos))]

            elif ad7606.rx_output_type != "raw":
                raise Exception("_rx_output_type undefined")

            # return datos[0] if len(ad7606.rx_enabled_channels) == 1 else datos
            return datos
        
        except TimeoutError as error:
            # No ha podido leer en el tiempo configurado => Lo sigo intentando las veces que faltan
            logger.error("="*20 + "ERROR" + "="*20) 
            logger.error(f"\t[IIO] - ERROR de Timeout en la lectura segura de datos desde el dispositivo (intento {intento+1}/{max_intentos})", exc_info=True)
            logger.error("="*20 + "FIN DEL ERROR " + "="*20)
            print(f"[IIO] - ERROR en la lectura segura de datos desde el dispositivo (intento {intento+1}/{max_intentos})")
            if (intento < max_intentos):
                # Estoy en uno de los intentos de recuperar la medida esperando
                time.sleep(0.500)
                pass
            else:
                # He hecho todos los intentos y no se ha recuperado. Lo intento reiniciando el sistema iio (buffer y dispositivo)
                # y probando una vez mas
                if not vida_extra:
                    vida_extra = True 
                    try:
                        ad7606 = reinicializar_iio("TimeoutError")
                    except Exception as e:
                        print(f"[IIO] No se pudo reinicializar el dispositivo tras tener un error de OSError: {e}")
                        logger.error("="*20 + "ERROR" + "="*20) 
                        logger.error(f"\t[IIO] No se pudo reinicializar el dispositivo tras tener un error de OSError", exc_info=True)
                        logger.error("="*20 + "FIN DEL ERROR " + "="*20)
                        logger.info("SE PARA LA CAPTURA")
                        time.sleep(0.100)
                        raise RuntimeError(f"{e}")
                else:
                    # Vuelvo a pasar por aqui despues de consumir la vida extra
                    vida_extra = False
                
            
        except OSError as error:
            # No ha podido leer por desconexion del ad7606 o problemas similares de connexion
            logger.error("="*20 + "ERROR" + "="*20) 
            logger.error(f"\t[IIO] - ERROR de OSError en la lectura segura de datos desde el dispositivo (intento {intento+1}/{max_intentos})", exc_info=True)
            logger.error("="*20 + "FIN DEL ERROR " + "="*20)
            print(f"[IIO - ERROR] en la lectura segura de datos desde el dispositivo (intento {intento+1}/{max_intentos})")
            # Reinicio sistema iio (buffer, dispositivo, etc) 
            try:
                ad7606 = reinicializar_iio("OSError")
            except Exception as e:
                print(f"[IIO] No se pudo reinicializar el dispositivo tras tener un error de OSError: {e}")
                logger.error("="*20 + "ERROR" + "="*20) 
                logger.error(f"\t[IIO] No se pudo reinicializar el dispositivo tras tener un error de OSError", exc_info=True)
                logger.error("="*20 + "FIN DEL ERROR " + "="*20)
                logger.info("SE PARA LA CAPTURA")
                time.sleep(0.100)
                raise RuntimeError(f"{e}")
            
        except Exception as e:
            # Otras excepciones desconocidas
            logger.error("="*20 + "ERROR" + "="*20) 
            logger.error("\t Error en la lectura segura de datos desde el dispositivo. Excepcion desconocida", exc_info=True)
            logger.error("="*20 + "FIN DEL ERROR " + "="*20)
            print("[ERROR]: Ha ocurrido un error desconocido en la lectura segura de datos desde el dispositivo")
            
            # Intento recuperar el buffer
            if (intento < max_intentos):
                # Estoy en uno de los intentos de recuperar la medida esperando
                try:
                    # Cancelamos cualquier transferencia bloqueada o corrupta en el kernel
                    if hasattr(ad7606, '_rxbuf') and ad7606._rxbuf is not None:
                        ad7606._rxbuf.cancel()  # Detiene la recolección actual y pone el puntero a cero
                    
                    # Lectura rápida "al vacío" para descartar datos residuales que hayan quedado atrapados en la cola FIFO del bus SPI
                    _ = ad7606._rx_buffered_data()
                    print("Buffer de libiio cancelado y limpiado con éxito.")
                except Exception as err_limpieza:
                    print(f"No se pudo purgar el buffer: {err_limpieza}")
                    pass
            else:
                # He hecho todos los intentos y no se ha recuperado. Lo intento reiniciando el sistema iio (buffer y dispositivo)
                # y probando una vez mas 
                if not vida_extra:
                    vida_extra = True 
                    try:
                        ad7606 = reinicializar_iio("DESCONOCIDO")
                    except Exception as e:
                        print(f"[IIO] No se pudo reinicializar el dispositivo tras tener un error de OSError: {e}")
                        logger.error("="*20 + "ERROR" + "="*20) 
                        logger.error(f"\t[IIO] No se pudo reinicializar el dispositivo tras tener un error de OSError", exc_info=True)
                        logger.error("="*20 + "FIN DEL ERROR " + "="*20)
                        logger.info("SE PARA LA CAPTURA")
                        time.sleep(0.100)
                        raise RuntimeError(f"{e}")
                else:
                    # Vuelvo a pasar por aqui despues de consumir la vida extra
                    vida_extra = False
    raise RuntimeError(f"[IIO] Kernel IIO irrecuperable tras {max_intentos} reintentos")




def leer_datos_continuos_ad7606():
    """Se encargará de realizar las medidas. De todas las medidas que vienen en el buffer de medidas, presenta en pantalla el valor de la medida de cada canal.
    """
    global ad7606
    global Estado
    global Cola_Medidas
    global ContinuarCapturando
    global ValoresCanales
    global nombre_fichero_estados
    global Configuracion

    logger.debug('Se inicia el modulo leer_datos_continuos_ad7606')
    ValoresCanales = [None, None, None, None, None, None, None, None] 
    
    if ad7606 is None:
        # Puede que venga de un error previo => intento reiniciarlo
        try:
            ad7606 = reinicializar_iio()
        except RuntimeError as error:
            # No se ha podido reinicializar el ad7606 despues de error de desconexion => Se tiene que parar la captura
            print("El dispositivo ad7606 no estaba definido y no se ha podido reinicializar")
            return
    
    configurar_teclado_o_crear_escuchador()
    ContinuarCapturando = True
    hora_inicio = datetime.now()
    Estado = "MIDIENDO"
    comienzo_medida = 0
    while ContinuarCapturando:
        comienzo_medida = time.time()
        mostrar_senal_vida(' ' + Estado + ' ............. ', hora_inicio)
        if (Plataforma == 'linux'): Comprobar_Teclado()
        try:
            # data = ad7606.rx()                      # Descargo el buffer
            data = lectura_segura_rx()
        except RuntimeError as error:
            # No se ha podido reinicializar el ad7606 despues d eerror de desconexion => Se para la captura
            ContinuarCapturando = False
            restaurar_teclado()
        except Exception as e:
            # Ha habido algún error en la lectura
            logger.error(" **** Ha ocurrido un error", exc_info=True)
            print("Ha ocurrido un error y no se han podido leer datos desde el dispositivo")
        else:
            if not data == None:
                tratar_estado_canales_medida_continua(data)
                
            tiempo_proceso_medida = time.time() - comienzo_medida
            # print(f"\nTiempo de proceso de datos: {tiempo_proceso_medida * 1000:.3f} milisegundos.\n")
            tiempo_parada = (Configuracion.MilisegundosEntreMedidas / 1000) - tiempo_proceso_medida
            if tiempo_parada > 0:
                time.sleep(tiempo_parada)
            else:
                print(f"Advertencia: No se puede esperar para el siguiente muestreo. El procesamiento de la medida tardó {tiempo_proceso_medida:.3f}seg. (>{Configuracion.MilisegundosEntreMedidas} mseg.)")

        




def leer_datos_ad7606():
    """Se encargará de leer la secuencia de medidas. Tratará alguna particularidad y con los valores,
    los trasladará a una funcion para que alimente la Cola. Las tensiones recibidas seran en formato milivoltios
    """
    global ad7606
    global Estado
    global Cola_Medidas
    global ContinuarCapturando
    global ValoresCanales
    global Configuracion

    logger.debug('Se inicia el modulo leer_datos_ad7606')

    seg_ultima_tension = 0                  # Ultimo segundo en el que se comprobó la tension para corte o reposicion  
    CadaXsegComprobarTension = 2            # Cada cuantos segundos se comprueba la tension
    ValoresCanales = [None, None, None, None, None, None, None, None] 

    if ad7606 is None:
        # Puede que venga de un error previo => intento reiniciarlo
        try:
            ad7606 = reinicializar_iio()
        except RuntimeError as error:
            # No se ha podido reinicializar el ad7606 despues de error de desconexion => Se tiene que parar la captura
            print("El dispositivo ad7606 no estaba definido y no se ha podido reinicializar")
            return
    
    configurar_teclado_o_crear_escuchador()
    seg_ultima_tension = datetime.now().second
    ContinuarCapturando = True
    hora_inicio = datetime.now()
    Estado = "MIDIENDO"
    while ContinuarCapturando:
        mostrar_senal_vida(' ' + Estado + ' ............. ', hora_inicio)
        if (Plataforma == 'linux'): Comprobar_Teclado()
        try:
            # data = ad7606.rx()                      # Descargo el buffer
            data = lectura_segura_rx()
        except RuntimeError as error:
            # No se ha podido reinicializar el ad7606 despues de error de desconexion => Se tiene que parar la captura
            ContinuarCapturando = False
            print()
            print("***** SE PARA LA CAPTURA *****")
            print()
            restaurar_teclado()
        except Exception as e:
            # Ha habido algún error desconocido en la lectura
            logger.error("="*20 + "ERROR" + "="*20) 
            logger.error("\t No se han podido leer datos desde el dispositivo. error desconocido", exc_info=True)
            logger.error("="*20 + "FIN DEL ERROR " + "="*20)
            print("[ERROR]: Ha ocurrido un error y no se han podido leer datos desde el dispositivo")
        else:
            if not data == None:
                Analizar_Medida(data)                   # Paso este lote de medidas, se llenará la cola y se actuará dependiendo del estado. Si toca, se detectará si hay evento y actuará
                if Configuracion.GrabarEstadoCanales:
                    # Periodicamente (cada X segundos para no cargar demasiado) se debe comprobar tension
                    seg_actual = datetime.now().second
                    if ((seg_actual >= (seg_ultima_tension + CadaXsegComprobarTension) % 60)):
                        seg_ultima_tension = seg_actual
                        # Han pasado dos segundos, debo comprobar la tension para ver si hay corte
                        tratar_estado_canales()        



def iniciar_captura_continua():
    """Se llega a esta función si se ha pulsado la C para captura continua. Se encargará de determinar y abrir el archivo en el que se cargarán los datos.
    Si se ha podido abrir el archivo se empieza a capturar desde el AD7606
    """
    global nombre_para_archivos
    global nombre_fichero_estados
    global Configuracion
    
    logger.debug('Se inicia el modulo iniciar_captura_continua')
    if Configuracion.GrabarVariaciones:
        print("")
        nombre_para_archivos = input(VERDE + "Especifique el nombre del fichero (se añadirá la fecha, hora y extensión txt): " + BLANCO)
        ahora = datetime.now()
        nombre_fichero_estados = ruta_capturas + 'ESTADOS_CANALES-' + nombre_para_archivos + '_' + ahora.strftime("%d_%m_%Y_%H_%M_%S") + '.txt'
        
        logger.info ("Se guardará la captura de estados en el archivo: " + nombre_fichero_estados)
        print("") 
        print("RECUERDA: Empieza la captura de señales, para detenerla debes pulsar la tecla 'F'") 
        print("") 
        
        try: 
            logger.debug('Se intenta crear el archivo de estados')
            fichero_estados = open (nombre_fichero_estados,'x')
            fichero_estados.write("ARCHIVO DE ESTADOS DE LOS CANALES\n")
            
            
            # Se escribe la cabecera en el archivo de texto
            texto = "Fecha y hora".ljust(25)        # Columna de la FECHA
            cadena = ""
            for ParDiferencial in Configuracion.CanalesDiferenciales:
                # Canales diferenciales
                cadena = "CH(" + str(ParDiferencial[0]) + '-' + str(ParDiferencial[1]) + ')'
                if ParDiferencial[0] in Configuracion.CanalesIntensidad:
                    # Es un canal de intensidad.
                    cadena = cadena + ' -[A]'
                else:
                    cadena = cadena + ' -[V]'
                texto = texto + cadena.rjust(15)
            for canal in Configuracion.Canales:
                # Miro si hay algun canal que no este dentro de los diferenciales y pongo su cabecera
                tratarcanalindividual = True
                for ParDiferencial in Configuracion.CanalesDiferenciales:
                    # Canales diferenciales
                    if canal in ParDiferencial:
                        # EL canal está en algún par diferencia
                        tratarcanalindividual = False
                        break
                if (tratarcanalindividual): 
                    cadena = "CH" + str(canal)
                    if canal in Configuracion.CanalesIntensidad:
                        # Es un canal de intensidad.
                        cadena = cadena + ' -[A]'
                    else:
                        cadena = cadena + ' -[V]'
                    texto = texto + cadena.rjust(15)
            fichero_estados.write(texto + '\n')
            fichero_estados.close()
            
        except FileNotFoundError:
            logger.error("*** ERROR EN LA CREACIÓN DEL ARCHIVO DE ESTADOS DE LOS CANALES")
            # exit
        else:
            #Se ha creado el archivo. Lo proceso
            logger.info("Se ha creado el archivo de estados de los canales")

    print('')
    print(ROJO + '**** Se inicia la captura ***' + BLANCO)
    print('')
    leer_datos_continuos_ad7606()                          #Saco la tarea de leer a una funcion específica por claridad
 





def iniciar_captura_eventos():
    """Se llega a esta función si se ha pulsado la C para capturar eventos. Se encargará de determinar y abrir el archivo en el que se cargarán los datos.
    Si se ha podido abrir el archivo se empieza a capturar desde el AD7606
    """
    global nombre_para_archivos
    global nombre_fichero_estados
    global Configuracion
    
    logger.debug('Se inicia el modulo iniciar_captura_eventos')
    if Configuracion.GrabarEstadoCanales:
        print("")
        nombre_para_archivos = input(VERDE + "Especifique el nombre del fichero (se añadirá la fecha, hora y extensión txt): " + BLANCO)
        ahora = datetime.now()
        nombre_fichero_estados = ruta_capturas + 'ESTADOS_CANALES-' + nombre_para_archivos + '_' + ahora.strftime("%d_%m_%Y_%H_%M_%S") + '.txt'
        
        logger.info ("Se guardará la captura de estados en el archivo: " + nombre_fichero_estados)
        print("") 
        print("RECUERDA: Empieza la captura de señales, para detenerla debes pulsar la tecla 'F'") 
        print("") 
        
        try: 
            logger.debug('Se intenta crear el archivo de estados')
            fichero_estados = open (nombre_fichero_estados,'x')
            fichero_estados.write("ARCHIVO DE ESTADOS DE LOS CANALES\n")
            
            
            # Se escribe la cabecera en el archivo de texto
            texto = "Fecha y hora".ljust(25)        # Columna de la FECHA
            cadena = ""
            for ParDiferencial in Configuracion.CanalesDiferenciales:
                # Canales diferenciales
                cadena = "CH(" + str(ParDiferencial[0]) + '-' + str(ParDiferencial[1]) + ')'
                if ParDiferencial[0] in Configuracion.CanalesIntensidad:
                    # Es un canal de intensidad.
                    cadena = cadena + ' -[A]'
                else:
                    cadena = cadena + ' -[V]'
                texto = texto + cadena.rjust(15)
            for canal in Configuracion.Canales:
                # Miro si hay algun canal que no este dentro de los diferenciales y pongo su cabecera
                tratarcanalindividual = True
                for ParDiferencial in Configuracion.CanalesDiferenciales:
                    # Canales diferenciales
                    if canal in ParDiferencial:
                        # EL canal está en algún par diferencia
                        tratarcanalindividual = False
                        break
                if (tratarcanalindividual): 
                    cadena = "CH" + str(canal)
                    if canal in Configuracion.CanalesIntensidad:
                        # Es un canal de intensidad.
                        cadena = cadena + ' -[A]'
                    else:
                        cadena = cadena + ' -[V]'
                    texto = texto + cadena.rjust(15)
            fichero_estados.write(texto + '\n')
            fichero_estados.close()
            
        except FileNotFoundError:
            logger.error("*** ERROR EN LA CREACIÓN DEL ARCHIVO DE ESTADOS DE LOS CANALES")
            # exit
        else:
            # Se ha creado el archivo. Lo proceso
            logger.info("Se ha creado el archivo de estados de los canales")

    print('')
    print(ROJO + '**** Se inicia la captura ***' + BLANCO)
    print('')
    leer_datos_ad7606()                          #Saco la tarea de leer a una funcion específica por claridad
 
 
 


def imprimir_menu_principal_continua():
    print("="*50)
    print("   MENÚ PRINCIPAL PARA CAPTURAS CONTINUAS")
    print("="*50)
    print(VERDE + "Pulsa 'X': Para salir")
    print("Pulsa 'C': Para iniciar la captura CONTINUA de datos" + BLANCO)
    print('')
    print(AMARILLO + "\t*****  Despues de iniciada la captura, tendrás las siguientes opciones:")
    print('')
    print("\t\tPulsa 'F': Para detener la captura de datos (despues de iniciada con 'C')" + BLANCO)
    print("")
    print('')
    print(f"Pulsa una tecla ==> ", end="", flush=True)
    time .sleep(0.1)




def menu_principal_continua():
    """Desde esta función se lanzará la captura continua la salida del programa. Es una especie de menú.
    Podría haberse incluido en la funcion principal (main).
    """
    
    logger.debug('Se muestra el menú principal')
    imprimir_menu_principal_continua()
    while True:
        if (Plataforma == 'linux'):
            sys.stdout.flush()                      # Llego hasta aqui despues de una captura y alli se han pulsado teclas. Limpio lo pulsado alli
            tcflush(sys.stdin, TCIOFLUSH)           # Llego hasta aqui despues de una captura y alli se han pulsado teclas. Limpio lo pulsado alli    
            teclapulsada = readchar.readkey()
        elif (Plataforma == 'windows'):
            while (msvcrt.kbhit()):
                # llego hasta aqui despues de una captura y alli se han pulsado teclas. Limpio lo pulsado alli
                teclapulsada = readchar.readkey()
            teclapulsada = readchar.readkey()
        
        if teclapulsada in (key.ENTER, key.CR, key.LF):
            # No hacemos nada o saltamos a la siguiente iteración
            pass
        elif len(teclapulsada) > 1:
            # Filtramos Teclas de Función (F1 a F12) y flechas
            # Las teclas de función, flechas, etc., devuelven secuencias como '\x1b[OP'
            pass
        elif (teclapulsada == 'c') or (teclapulsada == 'C'):
            time .sleep(0.1)
            print("\r" + " "*100, end="", flush=True)                   # Para borrar (en ocasiones imprime el valor anterior)
            print()    
            iniciar_captura_continua()
            print()
            print()
            print()
            imprimir_menu_principal_continua()
        elif (teclapulsada == 'x') or (teclapulsada == 'X'):    
            logger.debug('Se ha pulsado la X, se abandona la aplicación')
            time .sleep(0.1)
            print("\r" + " "*100, end="", flush=True)                   # Para borrar (en ocasiones imprime el valor anterior)
            print()
            print(ROJO + "\nHASTA LUEGO, LUCAS!!" + BLANCO)
            print()
            if ad7606: ad7606.rx_destroy_buffer()                      # Descargo el buffer
            break                                #Salida del bucle de peticion de tecla
        else:
            time .sleep(0.1)
            print("\r" + " "*100, end="", flush=True)                   # Para borrar (en ocasiones imprime el valor anterior)
            print(f"\rHas pulsado la tecla <{teclapulsada}> .NO ES UNA OPCION CORRECTA. Pulsa una tecla ==> ", end="", flush=True)
            time .sleep(0.1)





def imprimir_menu_principal_eventos():
    print(VERDE + "="*50)
    print("   MENÚ PRINCIPAL PARA CAPTURAS DE EVENTOS")
    print("="*50 + BLANCO)
    print(VERDE + "Pulsa 'X': Para salir")
    print("Pulsa 'C': Para iniciar la captura de datos" + BLANCO)
    print('')
    print(AMARILLO + "\t*****  Despues de iniciada la captura, tendrás las siguientes opciones:")
    print('')
    print("\t\tPulsa 'F': Para detener la captura de datos (despues de iniciada con 'C')")
    print("\t\tPulsa 'E': Para forzar la ocurrencia de un evento aunque no exista (despues de iniciada la captura con 'C')" + BLANCO)
    print("")
    print('')
    print(f"Pulsa una tecla ==> ", end="", flush=True)
    time .sleep(0.1)



def menu_principal_eventos():
    """Desde esta función se lanzará la captura de eventos o la salida del programa. Es una especie de menú.
    Podría haberse incluido en la funcion principal (main).
    """
    
    logger.debug('Se muestra el menú principal')
    imprimir_menu_principal_eventos()
    while True:
        if (Plataforma == 'linux'):
            sys.stdout.flush()                      # Llego hasta aqui despues de una captura y alli se han pulsado teclas. Limpio lo pulsado alli
            tcflush(sys.stdin, TCIOFLUSH)           # Llego hasta aqui despues de una captura y alli se han pulsado teclas. Limpio lo pulsado alli    
            teclapulsada = readchar.readkey()
        elif (Plataforma == 'windows'):
            while (msvcrt.kbhit()):
                # llego hasta aqui despues de una captura y alli se han pulsado teclas. Limpio lo pulsado alli
                teclapulsada = readchar.readkey()
            teclapulsada = readchar.readkey()
        
        if teclapulsada in (key.ENTER, key.CR, key.LF):
            # No hacemos nada o saltamos a la siguiente iteración
            pass
        elif len(teclapulsada) > 1:
            # Filtramos Teclas de Función (F1 a F12) y flechas
            # Las teclas de función, flechas, etc., devuelven secuencias como '\x1b[OP'
            pass
        
        elif (teclapulsada == 'c') or (teclapulsada == 'C'):    
            time .sleep(0.1)
            print("\r" + " "*100, end="", flush=True)                   # Para borrar (en ocasiones imprime el valor anterior)
            print()
            iniciar_captura_eventos()
            print()
            print()
            print()
            imprimir_menu_principal_eventos()
        elif (teclapulsada == 'x') or (teclapulsada == 'X'):    
            logger.info('Se ha pulsado la X, se abandona la aplicación')
            time .sleep(0.1)
            print("\r" + " "*100, end="", flush=True)                   # Para borrar (en ocasiones imprime el valor anterior)
            print()
            print(ROJO + "\nHASTA LUEGO, LUCAS!!" + BLANCO)
            print(ROJO + "Y recuerda: PENSAR ES LO QUE NOS HACE HUMANOS. PIENSA, APRENDE, CONSTRUYE, RAZONA....." + BLANCO)
            print()
            if ad7606: ad7606.rx_destroy_buffer()                       # Descargo el buffer
            break                                                       # Salida del bucle de peticion de tecla
        else:
            time .sleep(0.1)
            print("\r" + " "*100, end="", flush=True)                   # Para borrar (en ocasiones imprime el valor anterior)
            print(f"\rHas pulsado la tecla <{teclapulsada}> .NO ES UNA OPCION CORRECTA. Pulsa una tecla ==> ", end="", flush=True)
            time .sleep(0.1)



def calibrar():
    """ Dependiendo de, sobre todo, el oversampling, elige el tamaño del buffer para medir cada vez los segundos de bufer configurados.
    Midiendo cerca de un segundo se grarantiza que da tiempo la limpieza de valores viejos de la cola cuando viene una nueva oleada
    Para evitar problemas en la calibracion se establece la estrategia de realizar intentos con cada vez mas retraso entre la creación y la lectura"""
    global ad7606
    global Configuracion
    global Tamanobuffer
    
    INTENTOS = 7
    num_intento = 1
    retraso_base = 300
    ha_habido_errores = True
    logger.debug('Se inicia la calibración')
    
    while (ha_habido_errores):
        print(f"CALIBRANDO (Intento {num_intento} / {INTENTOS}) ........ ")
        retraso_a_aplicar = retraso_base * num_intento
        try:
            ad7606.rx_destroy_buffer()                  # Hay que destruir para que coja el nuevo tamaño
            time.sleep(retraso_a_aplicar / 1000)
            ad7606.rx_buffer_size = TAMANOBUFFER
            time.sleep(retraso_a_aplicar / 1000)
            datos = ad7606.rx()      
            nsInicial = datos[0][0]
            nsFinal = datos[0][datos[0].size - 1]
            num_muestras_para_buffer = int(Configuracion.SegundosBuffer * 1000000000 * TAMANOBUFFER / (nsFinal - nsInicial))
            Tamanobuffer = num_muestras_para_buffer
            ad7606.rx_destroy_buffer()                  # Hay que destruir para que coja el nuevo tamaño
            time.sleep(retraso_a_aplicar / 1000)
            ad7606.rx_buffer_size = Tamanobuffer
            ha_habido_errores = False
        except:
            num_intento += 1
            ha_habido_errores = True
            if (num_intento > INTENTOS):
                logger.info(f"No ha sido posible calibrar. Se han realizado {num_intento} intentos. Se saldrá de la aplicación.")
                print(f"No ha sido posible calibrar. Se han realizado {num_intento} intentos. Se saldrá de la aplicación.")
                return False

    logger.info('PARÁMETROS GENERALES DE CONFIGURACIÓN DE TRANSMISIÓN Y MEDIDAS')
    logger.info("\t\tTamaño del buffer calculado para los segundos de muestra configurados = " + str(Tamanobuffer))
    logger.debug(f'Se acaba con la calibración en el intento {num_intento}.')
    print(f'Se acaba con la calibración en el intento {num_intento}.')
    return True





def forzar_reset_buffer(device_num=0):
    """Desactiva el buffer por sysfs antes de inicializar, por si quedó activo.
    Solo se ejecuta en local. No si se está haciendo una lectura remota"""
    if Plataforma == 'linux':
        # Solamente puedo desbloquear el buffer si está corriendo en plataforma linux, que es lo habitual por otra parte (RPI)
        path = f"/sys/bus/iio/devices/iio:device{device_num}/buffer/enable"
        try:
            with open(path) as f:
                state = f.read().strip()
            if state == "1":
                print(f"[RESET Buffer activo en iio:device{device_num}, forzando disable...")
                logger.info(f"[RESET: El buffer estaba bloqueado de ejecuciones anteriores o paralelas. Buffer activo en iio:device{device_num}, Forzando disable...")
                logger.info(f"[RESET: Se ejecuta el comando:  echo 0 > /sys/bus/iio/devices/iio:device{device_num}/buffer/enable")
                with open(path, "w") as f:
                    f.write("0\n")
        except PermissionError:
            import subprocess
            subprocess.run(["sudo", "tee", path], input=b"0\n", check=True)
        except FileNotFoundError:
            pass                                                    # El dispositivo no existe, ignorar






def iniciar_ad7606():
    """ Inicia el elemento ad7606 y hace las configuraciones previas. Escribe en el log los parametros de configuración"""
    global ad7606
    global Configuracion
    global Escalas_Canales
    global Offset_Canales

    INTENTOS = 3
    num_intento = 1
    retraso_base = 300
    ha_habido_errores = True
    logger.debug('Se inicia el elemento ad7606')
    forzar_reset_buffer(0)
    while (ha_habido_errores):
        print(f"Inicializando dispositivo ad7606 (Intento {num_intento} / {INTENTOS}) ........ ")
        retraso_a_aplicar = retraso_base * num_intento
        try:
            ad7606 = adi.ad7606(uri=Configuracion.uri, device_name="ad7606-8")
            sc = ad7606.scale_available
            ad7606.channel[7].scale = sc[-1]                                    # Poner la escala mayor ( ad7606.channel[ad_channel].scale = "0.30")
            for i in range (0,8):
                Escalas_Canales[i] =  ad7606.channel[i+1].scale
                Offset_Canales[i] = 0
            ad7606.rx_output_type = "SI"
            ad7606._ctx.set_timeout(TIMEOUT_LECTURA)
            ad7606.oversampling_ratio = Configuracion.Oversampling
            # ad7606.rx_buffer_size = TAMANOBUFFER
            ha_habido_errores = False
        except Exception as e:
            num_intento += 1
            ha_habido_errores = True
            time.sleep(retraso_a_aplicar / 1000)
            if (num_intento > INTENTOS):
                logger.info(f"No ha sido posible inicializar el dispositivo. Se han realizado {num_intento-1} intentos. Se saldrá de la aplicación.")
                print(f"No ha sido posible inicializar el dispositivo. Se han realizado {num_intento-1} intentos. Se saldrá de la aplicación.")
                return False

    return True






def configuracion():
    """ Lee los parámetros de configuración desde el archivo CONFIG.ini.    
    Leo todos los parámetros auqnue algunos no sean d eaplic<ación. Por ejemplo aunque vaya a hacer una medida
    de eventos leo los parámetros de medidas continuas"""
    global ruta_capturas
    global Configuracion
    global ruta_configuracion
    
    logger.debug('Se inicia el módulo de configuración')
    Configuracion = ConfiguracionMedidas()
    Configuracion.LeerArchivoConfiguracion(ruta_configuracion + 'CONFIG.ini')
    cadena = Configuracion.TipoPlaca                                            # Cambio y restauro el tipo d eplaca para que se actualice tension_central_entrada_ad7606
    Configuracion.TipoPlaca = "Versión 1"                                       # Cambio y restauro el tipo d eplaca para que se actualice tension_central_entrada_ad7606
    Configuracion.TipoPlaca = cadena                                            # Cambio y restauro el tipo d eplaca para que se actualice tension_central_entrada_ad7606
    logger.info('PARÁMETROS DE MEDIDA CONFIGURADOS')
    logger.info("\t\tTipo de medidas = " + str(Configuracion.TipoMedida))
    logger.info("\t\tURI del dispositivo de medida = " + str(Configuracion.uri))
    logger.info("\t\tTipo de placa = " + str(Configuracion.TipoPlaca))
    logger.info("\t\tSegundos a meter en el buffer = " + str(Configuracion.SegundosBuffer))
    logger.info("\t\tCanales activados = " + str(Configuracion.Canales))
    logger.info("\t\tCanales diferenciales = " + str(Configuracion.CanalesDiferenciales))
    logger.info("\t\tCanales de intensidad = " + str(Configuracion.CanalesIntensidad))
    logger.info("\t\tOffset de los canales = " + str(Configuracion.OffsetCanales))
    logger.info("\t\tOversampling = " + str(Configuracion.Oversampling))
    logger.info("\t\tConfigurada relación de transformación (V = k * I) = " + str(Configuracion.transformacionTensionIntensidad))
    logger.info("\t\tConfigurada relación de transformación de tensión (Vreal = k * Vmedida) = " + str(Configuracion.transformacionTensionReal))
    logger.info("\t\tCalcular RMS de los canales = " + str(Configuracion.CalcularRMS))
    logger.info("\t\tUmbrales para considerar variación en los canales = " + str(Configuracion.ValoresConsiderarVariacion))
    logger.info("\t\tTensión central de entrada al AD7606 (por tipo de placa) = " + str(Configuracion.tension_central_entrada_ad7606))
    match Configuracion.TipoMedida:
        case 'Eventos':
            logger.info("\t\tUmbrales de eventos configurados = " + str(Configuracion.UmbralesEventos))
            logger.info("\t\tSegundos capturados antes del evento = " + str(Configuracion.TiempoCapturaEventos / 1000000))
            logger.info("\t\tSegundos capturados despues del evento = " + str(Configuracion.TiempoCapturaPostEventos / 1000000))
            logger.info("\t\tGrabar estado de los canales = " + str(Configuracion.GrabarEstadoCanales))

        case 'Continua':
            logger.info("\t\tGrabar variaciones en los canales = " + str(Configuracion.GrabarVariaciones))
            logger.info("\t\tMilisegundos entre medidas consecutivas = " + str(Configuracion.MilisegundosEntreMedidas))









def limpieza():
    # Ejecuta una limpieza por si ha habido errores, se ha pulsado Ctrl-C u otros motivos desconocidos que pudieran dejar colgado el buffer de iio
    global ad7606
    
    # Limpieza de teclado por salida erronea para que no quede atascado el escuchador
    # Esto se ejecuta SIEMPRE, incluso si el programa falla
    if (Plataforma == 'linux'):
        termios.tcsetattr(sys.stdin, termios.TCSADRAIN, old_settings_teclas)
        # print("Teclado restaurado para evitar que el escuchador lo pudiera dejar colgado.")
        logger.debug("Teclado restaurado para evitar que el escuchador lo pudiera dejar colgado.")
    
    
    # Paso a limpiar el buffer para que no quede atascado e impida capturas posteriores    
    if ad7606 is None:
        return
    # print("[Limpieza] Liberando dispositivo ADI...")
    logger.debug("[Limpieza] Liberando dispositivo ADI...")
    try:
        ad7606.rx_destroy_buffer()
        # ad7606 = None  (DA ERROR)
        # print("Limpieza de buffer terminada OK")
        logger.debug("Limpieza de buffer terminada OK")
    except Exception as e:
        print(f"[Limpieza de buffer] Error: {e}")
        logger.error(f"[Limpieza de buffer] Error: {e}")


        




            
def main():
    global old_settings_teclas
    global logger
    global Plataforma
    
    retorno_valido = False
    try:
        old_settings_teclas = termios.tcgetattr(sys.stdin)
        print('\x1bc')
        nombre_fichero_log = 'logs/' + datetime.now().strftime("%d_%m_%Y_%H_%M_%S") + '.log'
        #logging.basicConfig(format='%(asctime)s-[%(levelname)s] - %(message)s', datefmt='%d-%m-%y %H:%M:%S', level=logging.DEBUG)
        logging.basicConfig(format='[%(levelname)s] - %(asctime)s - %(message)s', datefmt='%d-%m-%y %H:%M:%S', level=logging.DEBUG, filename=nombre_fichero_log)
        logger = logging.getLogger()
        logger.debug('Se inicia la aplicación')
        if (os.name == 'nt'): 
            Plataforma = 'windows'
        elif (os.name == 'posix'): 
            Plataforma = 'linux'
        configuracion()
        retorno_valido = iniciar_ad7606()
        if retorno_valido:
            retorno_valido = calibrar()
            if retorno_valido:
                match Configuracion.TipoMedida:
                    case 'Eventos':
                        menu_principal_eventos()
                    case 'Continua':
                        menu_principal_continua()

    except Exception:
        # GESTOR GLOBAL DE ERRORES NO CONTROLADOS
        # Esto captura cualquier error que no haya sido manejado antes
        # if ad7606: ad7606.rx_destroy_buffer()                                           # Descargo el buffer par aevitar que quede cautivo para usos posteriores de otro programa
        print("\n" + "="*50)
        print("ERROR NO CONTROLADO DETECTADO")
        print("="*50)
        # traceback.format_exc() te da el error detallado (file, line, error type)
        print(traceback.format_exc())
        print("="*50)



        
        
atexit.register(limpieza)                                                       # Se ejecutar una limpieza en la salida

for sig in (signal.SIGINT, signal.SIGTERM, signal.SIGHUP):                      # Se ejecutar una limpieza si se ha pulsado Ctrl-C
    signal.signal(sig, lambda s, f: (limpieza(), sys.exit(0)))
        
        

if __name__ == '__main__':
    main()
    logger.debug("===== SALIDA DE LA APLICACIÓN =======.")
            
    
