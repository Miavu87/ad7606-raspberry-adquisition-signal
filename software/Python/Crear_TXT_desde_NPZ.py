# Copyright (C) 2026 JMCC
# SPDX-License-Identifier: GPL-3.0-or-later
#
# Este programa es software libre: puedes redistribuirlo y/o modificarlo
# bajo los términos de la Licencia Pública General de GNU publicada por
# la Free Software Foundation, ya sea la versión 3 o posterior.
# Se distribuye SIN NINGUNA GARANTÍA. Ver <https://www.gnu.org/licenses/>.

"""
A partir de un NPZ de almacenamiento de la Cola, se crea el clásico archivo TXT de valores por columnas. Para claridad de datos
Se ha sacado del programa principal porque Raspberry tarda del orden de 1 minuto en crear el archivo, por la gran cantidad de datos
"""


from tkinter import filedialog
import numpy as np
import os
import zipfile
import json
from ClaseConfiguracion import ConfiguracionMedidas


############ CONFIGURACIONES ############
ComprimirCapturas = False                               # Configurar si los archivos de captura se meten en un zip o no. Para ahorrar espacio
ruta_capturas = "capturas/"                             # Para configurar donde grabar las capturas



############ VARIABLES GLOBALES ############
nombre_archivo_evento = ''
Configuracion = None


############ LEIDO DEL NPZ  ############
Cola_Medidas = [[], [], [], [], [], [], [], [], [], []]         # Datos de los muestreos de los canales (nanosegundos , CH1 (en milivoltios), CH2....). Lista de NParray 








def CalcularValorCanal(ch, milivoltios):
    """Transforma la tensión medida (en milivoltios) en el valor que se pretende medir. Por ejemplo en amperios o voltios.
    La señal estará centrada en el valor que diga la configuracion dependiendo del tipo de placa"""
    if ch in Configuracion.CanalesIntensidad:
        # Es un canal de intensidad. La transformación depende de la resistencia de shunt, conmutadores, etc....
        valor = round((((milivoltios - Configuracion.tension_central_entrada_ad7606 * 1000) * Configuracion.transformacionTensionReal[ch - 1] / 1000) - Configuracion.OffsetCanales[ch - 1]) / (Configuracion.transformacionTensionIntensidad[ch - 1]), 3)
    else:
        valor = round(((milivoltios - Configuracion.tension_central_entrada_ad7606 * 1000) * Configuracion.transformacionTensionReal[ch - 1] / 1000) - Configuracion.OffsetCanales[ch - 1], 3)
    return valor





def AjustarTiempos(Origen, cola):
    """ Ajusta los tiempos, modificando los tiempos y referenciandolos al valor recibido como Origen.
    Los deja como Microsegundos con precision de nanosegundos"""
    
    # for indice in range(0,len(cola[0])):
    #     cola[0][indice] = round((cola[0][indice] - Origen) / 1000, 3)
    cola[0] = (cola[0] - Origen) / 1000
    np.round(cola[0], 3, out=cola[0])




def comprimir_archivos_evento(ficheros): 
    """ Se recibe un array con los archivos a comprimir. Por problema de espacio en el dispositivo puede ser interesante comprimir el archivo txt generado en el evento
        Posteriormente, borra el archivo .txt para liberar espacio
        """
    archivo_zip = zipfile.ZipFile(ficheros[0].replace('.txt', '.zip'), 'w')
    for fichero in ficheros:
        archivo_zip.write(fichero, os.path.split(fichero)[1], compress_type=zipfile.ZIP_DEFLATED)
        os.remove(fichero)
    archivo_zip.close()









def Exportar_Evento_TXT():
    """
    Desde la cola cargada crea los archivos TXT de exportación
    """
    global Cola_Medidas
    global nombre_archivo_evento
    global Configuracion
    
    archivos_eventos = []

    AjustarTiempos(Configuracion.nanos_evento, Cola_Medidas)
    # Se crea el archivo de evento. Tendrá en cuenta los pares diferenciales
    nombre_fichero_evento_dif =  nombre_archivo_evento + '.txt'

    try: 
        fichero_ev = open (nombre_fichero_evento_dif,'w')
    except FileNotFoundError:
        print("********** ERROR EN LA CREACIÓN DEL ARCHIVO DEL EVENTO")
    else:
        archivos_eventos.append(nombre_fichero_evento_dif)
        print ("\tArchivo de eventos creado: " + nombre_fichero_evento_dif)  
        fichero_ev.write('EVENTO\n')
        fichero_ev.write(Configuracion.Fecha_evento + "\n")

        # Se escribe la cabecera en el archivo de texto
        fichero_ev.write ("Tiempo(useg)".ljust(20))
        for ParDiferencial in Configuracion.CanalesDiferenciales:
            # Canales diferenciales
            if ParDiferencial[0] in Configuracion.CanalesIntensidad:
                # Es un canal de intensidad.
                fichero_ev.write (("CH(" + str(ParDiferencial[0]) + '-' + str(ParDiferencial[1]) + ')-(A)').rjust(15))
            else:
                fichero_ev.write (("CH(" + str(ParDiferencial[0]) + '-' + str(ParDiferencial[1]) + ')-(V)').rjust(15))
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
                if canal in Configuracion.CanalesIntensidad:
                    # Es un canal de intensidad.
                    fichero_ev.write (("CH" + str(canal) + '-(A)').rjust(15))
                else:
                    fichero_ev.write (("CH" + str(canal) + '-(V)').rjust(15))
        fichero_ev.write ("\n")

        # Se escriben los datos
        for indice in range(0, len(Cola_Medidas[0])):
            cadena = "{:.3f}".format(Cola_Medidas[0][indice]).replace('.',',').ljust(20)  
            for ParDiferencial in Configuracion.CanalesDiferenciales:
                valordiferencial = Cola_Medidas[ParDiferencial[0]][indice] - Cola_Medidas[ParDiferencial[1]][indice]
                valordiferencial = CalcularValorCanal(ParDiferencial[0], valordiferencial)
                cadena = cadena + "{:.3f}".format(valordiferencial).replace('.',',').rjust(15)  

            for canal in Configuracion.Canales:
                # Miro si hay algun canal que no este dentro de los diferenciales y haya que recoger sus datos
                tratarcanalindividual = True
                for ParDiferencial in Configuracion.CanalesDiferenciales:
                    # Canales diferenciales
                    if canal in ParDiferencial:
                        # EL canal está en algún par diferencia
                        tratarcanalindividual = False
                        break
                if (tratarcanalindividual): cadena = cadena + "{:.3f}".format(CalcularValorCanal(canal, Cola_Medidas[canal][indice])).replace('.',',').rjust(15)
            fichero_ev.write(cadena + '\n')  
  
        if not(fichero_ev.closed):  fichero_ev.close() 
        
        if (len(Configuracion.CanalesDiferenciales) != 0):
            #   Hay canales diferenciales, por lo que, además, creo el archivo de datos en crudo (sin tener en cuenta las diferencias. Para análisis)
            nombre_fichero_evento_raw =  nombre_archivo_evento + '_RAW.txt'
            try: 
                fichero_ev = open (nombre_fichero_evento_raw,'w')
            except FileNotFoundError:
                print("********** ERROR EN LA CREACIÓN DEL ARCHIVO DEL EVENTO")
            else:
                archivos_eventos.append(nombre_fichero_evento_raw)
                print ("\tArchivo de eventos creado (RAW): " + nombre_fichero_evento_raw)  
                fichero_ev.write('EVENTO\n')
                fichero_ev.write(Configuracion.Fecha_evento + "\n")
                
                # Se escribe la cabecera en el archivo de texto
                fichero_ev.write ("Tiempo(useg)".ljust(20))
                for canal in Configuracion.Canales:
                    fichero_ev.write (("CH" + str(canal) + '-(V)').rjust(15))
                fichero_ev.write ("\n")
                
                # Se escriben los datos
                for indice in range(0,len(Cola_Medidas[0])):
                    cadena = "{:.3f}".format(Cola_Medidas[0][indice]).replace('.',',').ljust(20)  
                    for canal in Configuracion.Canales:
                        cadena = cadena + "{:.3f}".format(CalcularValorCanal(canal, Cola_Medidas[canal][indice])).replace('.',',').rjust(15)
                    fichero_ev.write(cadena + '\n')   

    if not(fichero_ev.closed):  fichero_ev.close()
    print('Evento exportado')
    if (ComprimirCapturas): comprimir_archivos_evento(archivos_eventos)
 
 


def Importar_NPZ(archivo):
    """Se importa a una Cola los datos desde un archivo NPZ"""
    global Cola_Medidas
    global Configuracion
    global nombre_archivo_evento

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

        if len(lectura_npz) > 9:
            # En el NPZ figura la configuración (grabado con Python)
            conf = lectura_npz['configuracion']                            # CONFIGURACION
            # Configuracion.Cargar_valores_desde_cadena(conf.item())

            # Si lo grabaste con np.frombuffer, aquí verás un array de números (bytes)
            Configuracion.Cargar_valores_desde_cadena(lectura_npz['configuracion'].tobytes().decode('utf-8'))
            
            
            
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
        Importar_NPZ(filename)
        Exportar_Evento_TXT()
    print ('Se acabó')

