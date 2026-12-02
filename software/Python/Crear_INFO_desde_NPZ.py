# Copyright (C) 2026 JMCC
# SPDX-License-Identifier: GPL-3.0-or-later
#
# Este programa es software libre: puedes redistribuirlo y/o modificarlo
# bajo los términos de la Licencia Pública General de GNU publicada por
# la Free Software Foundation, ya sea la versión 3 o posterior.
# Se distribuye SIN NINGUNA GARANTÍA. Ver <https://www.gnu.org/licenses/>.

"""
A partir de un NPZ de almacenamiento de la Cola, se crea el archivo de informacion del evento
"""

from tkinter import filedialog
import numpy as np
import os
import zipfile
from ClaseConfiguracion import ConfiguracionMedidas
import json

############ CONFIGURACIONES ############
ruta_capturas = "capturas/"                             # Para configurar donde grabar las capturas



############ VARIABLES GLOBALES ############
nombre_archivo_evento = ''
Configuracion = None




def Exportar_Evento_INFO():
    """
    Desde la cola cargada crea los archivos TXT de exportación
    """
    global nombre_archivo_evento
    global Configuracion
    
    nombre_fichero_evento =  nombre_archivo_evento + '.info'

    try: 
        with open (nombre_fichero_evento,'w') as fichero_ev:
            fichero_ev.write('EVENTO\n')
            fichero_ev.write(Configuracion.Fecha_evento + "\n")
            fichero_ev.write("CONFIGURACION" + "\n")
            diccionario = Configuracion.ExportarValores_diccionario()
            cadena = json.dumps(diccionario, indent=4, ensure_ascii=False)
            fichero_ev.write(cadena + "\n")
    except FileNotFoundError:
        print("********** ERROR EN LA CREACIÓN DEL ARCHIVO DEL EVENTO")

    print('INFO exportada')

 
 



def Importar_NPZ(archivo):
    """Se importa a una Cola los datos desde un archivo NPZ"""
    global nombre_archivo_evento
    global Configuracion

    try:
        lectura_npz = np.load(archivo)
    except:
        print('No se ha podido cargar el archivo. Puede que el tipo sea incorrecto')
    else:
        nombre_archivo_evento = archivo.replace('.npz', '')         # Lo dejo son extensión. Se coloca despues
        if len(lectura_npz) > 9:
            # En el NPZ figura la configuración (grabado con Python)
            conf = lectura_npz['configuracion']                            # CONFIGURACION
            # Configuracion.Cargar_valores_desde_cadena(conf.item())

            # Si lo grabaste con np.frombuffer, aquí verás un array de números (bytes)
            Configuracion.Cargar_valores_desde_cadena(lectura_npz['configuracion'].tobytes().decode('utf-8'))





if __name__ == '__main__':
    Configuracion = ConfiguracionMedidas()
    # Mostrar el diálogo para abrir un archivo.
    while True:
        filename = filedialog.askopenfilename(initialdir=ruta_capturas, filetypes = [('Numpy Array (*.npz)','EVENTO*.npz')])
        if len(filename) == 0:
            break
        Importar_NPZ(filename)
        Exportar_Evento_INFO()
    print ('Se acabó')

