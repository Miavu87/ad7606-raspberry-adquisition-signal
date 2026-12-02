# Copyright (C) 2026 JMCC
# SPDX-License-Identifier: GPL-3.0-or-later
#
# Este programa es software libre: puedes redistribuirlo y/o modificarlo
# bajo los términos de la Licencia Pública General de GNU publicada por
# la Free Software Foundation, ya sea la versión 3 o posterior.
# Se distribuye SIN NINGUNA GARANTÍA. Ver <https://www.gnu.org/licenses/>.

from configparser import ConfigParser

class ConfiguracionMedidas:
    # ############ CONFIGURACIONES QUE SE LEEN DEL ARCHIVO CONFIG.INI ############
    # Parametros generales
    uri = 'ip:rpijmcc.local'                                # uri del dispositivo. Para RPI será ('local:'
    _TipoPlaca = 'Versión 106'                               # Versión de la placa utilizada Tomará los valores => [(Versión 1 ó Versión 5 ó Versión 106]
    TipoMedida = 'Eventos'                                  # Tipo de medida continua o por eventos. La continua da mensajes en pantalla pero no graba datos.[Continua ó Eventos]
    ComprimirCapturas = False                               # Configurar si los archivos de captura se metren en un zip o no. Para ahorrar espacio
    SegundosBuffer = 0.0                                    # Segundos que se almacenan en el bufer de las medidas. Depende del tamaño de la muestra que es el que se configura
    # Parametros generales de las medidas
    Canales = []                                            # Canales tenidos en cuenta y que se quieren medir (1..8
    CanalesDiferenciales = []                               # Array de Pares de canales diferenciales. Array Vacio si no hubiera.
    CanalesIntensidad = []                                  # Canales que miden intensidad para aplicar la transformacion de intensidad
    OffsetCanales = []                                      # Valores, para cada canal (V, que esta desplazada la medida. VAlor que corresponde al cero
    Oversampling = 1                                        # Configuración de oversampling [1, 2, 4, 8, 16, 32, 64] 
    transformacionTensionIntensidad = []                    # Para cada canal (pueden ser diferentes: Coeficiente de transformacion de I a V ==> V = k * I
    transformacionTensionReal = []                          # # Para cada canal (pueden ser diferentes: Coeficiente de transformacion de la tension medida a la real Real = k * Medida  (depende de los conmutadores de la placa
    CalcularRMS = [True, True, True, True, True, True, True, True] # Se indica si calcular el RMS en el estado de los canales
    ValoresConsiderarVariacion = [0, 0, 0, 0, 0, 0, 0, 0]   # Valores (en lo que mida el canal, para cada canal, para determinar la variación máxima para considerar que la señal no ha variado  
    # Parametros de las medidas de eventos
    UmbralesEventos = [0, 0, 0, 0, 0, 0, 0, 0]              # Valores, para cada canal (V ó A, que si se sobrepasan supone un evento (CH1 en adelante 
                                                            # En el caso de un par diferencial, el umbral será el figurado en el primer canal del par
    TiempoCapturaEventos = 0                                # Número de microsegundos de medidas almacenadas en la cola al ocurrir un evento (pre evento
    TiempoCapturaPostEventos = 0                            # Número de microsegundos de medidas a trasmitir despues de ocurrir un evento (post evento
    GrabarEstadoCanales = True                              # Se indicará si grabar archivo de variaciones en el estado de los canales
    # Parametros de las medidas continuas
    GrabarVariaciones = True                                # Configurar si en medidas continuas grabar los cambios de estado
    MilisegundosEntreMedidas = 500                          # Milisegundos entre la toma de medidas continuas 

    # Configuracion del pseudo osciloscopio
    MilisegundosOnda = 2000                                 # Longitud de la onda mostrada. TAmaño almacenado en la Cola
    MilisegundosBuffer = 1000                                   # Numero de milisegundos almacenados en el buffer. Cada cuantos milisegundos se mide y por lo tanto se actualiza la onda (pantalla


    # ############ FIN DE LAS CONFIGURACIONES QUE SE LEEN DEL ARCHIVO CONFIG.INI ############
    nanos_evento = 0                                            # Nanosegundos a los que se produce un evento o evento forzado
    Fecha_evento = ''                                           # Fecha y hora a los que se produce el evento. Solo tiene uso en configuraciones de los archivos NPZ


    # ############ CONFIGURACIONES QUE NO SE LEEN DEL ARCHIVO CONFIG.INI PERO QUE SON VALORES DERIVADOS DE ESTOS ############
    tension_central_entrada_ad7606 = 0.0;                       # Tension de salida en la que se centra la señal que acomete al AD7606. Por ciruito es 2.5 en la placa v106
                                                                # Se actualiza cuando cambia TipoPlaca

    
    @property
    def TipoPlaca(self):
        """Equivalente al get => _TipoPlaca;"""
        return self._TipoPlaca
    
    
    @TipoPlaca.setter
    def TipoPlaca(self, value):
        """Equivalente al set { ... }"""
        # Solo actuamos si el valor realmente cambió
        if self._TipoPlaca != value:
            self._TipoPlaca = value
            self.__hay_cambios_tipo_placa()
    
    
    
    
    def __hay_cambios_tipo_placa(self):
        if self._TipoPlaca == "Versión 1":
            self.tension_central_entrada_ad7606 = 0.0
            
        elif self._TipoPlaca == "Versión 5":
            self.tension_central_entrada_ad7606 = 0.0
            
        elif self._TipoPlaca == "Versión 106":
            self.tension_central_entrada_ad7606 = 2.5
        
        # Opcional: un else para manejar valores no esperados
        else:
            print(f"Advertencia: {self._TipoPlaca} no es una versión de placa reconocida.")
    

    
    
    def __init__(self, A_copiar=None):
        self.Canales = []
        self.CanalesDiferenciales = []
        self.CanalesIntensidad = []
        self.OffsetCanales = []
        self.transformacionTensionIntensidad = []
        self.transformacionTensionReal = []
        self.CalcularRMS = []
        self.ValoresConsiderarVariacion = []
        self.UmbralesEventos = []
        if A_copiar is not None:
            self.CopiarDesde(A_copiar)



    def CopiarDesde(self, copiar):
        # Necesito hacer copia profunda para no tener referencia y poder tener dos variables independientes
        self.ruta_capturas = copiar.ruta_capturas
        self.uri = copiar.uri
        self.TipoPlaca = copiar.TipoPlaca
        self.__hay_cambios_tipo_placa()
        self.TipoMedida = copiar.TipoMedida
        self.ComprimirCapturas = copiar.ComprimirCapturas
        self.SegundosBuffer = copiar.SegundosBuffer

        self.Canales =  list(copiar.Canales)
        self.CanalesDiferenciales = list(copiar.CanalesDiferenciales)
        self.CanalesIntensidad = list(copiar.CanalesIntensidad)
        self.OffsetCanales = list(copiar.OffsetCanales)
        self.Oversampling = copiar.Oversampling
        self.transformacionTensionIntensidad = list(copiar.transformacionTensionIntensidad)
        self.transformacionTensionReal = list(copiar.transformacionTensionReal)
        self.CalcularRMS = list(copiar.CalcularRMS)
        self.ValoresConsiderarVariacion = list(copiar.ValoresConsiderarVariacion)

        self.UmbralesEventos = list(copiar.UmbralesEventos)
        self.TiempoCapturaEventos = copiar.TiempoCapturaEventos
        self.TiempoCapturaPostEventos = copiar.TiempoCapturaPostEventos
        self.GrabarEstadoCanales = copiar.GrabarEstadoCanales

        self.GrabarVariaciones = copiar.GrabarVariaciones
        self.MilisegundosEntreMedidas = copiar.MilisegundosEntreMedidas

        self.MilisegundosOnda = copiar.MilisegundosOnda
        self.MilisegundosBuffer = copiar.MilisegundosBuffer

        self.nanos_evento = copiar.nanos_evento
        self.Fecha_evento = copiar.Fecha_evento


    def EsIgual (self, segunda):
        # Compara todos los campos entre dos variables de la clase
        esigual = False
        if segunda is None: return False
        esigual = (self.ruta_capturas == segunda.ruta_capturas and
            self.uri == segunda.uri and
            self.TipoPlaca == segunda.TipoPlaca and
            self.TipoMedida == segunda.TipoMedida and
            self.ComprimirCapturas == segunda.ComprimirCapturas and
            self.SegundosBuffer == segunda.SegundosBuffer and

            self.Canales == segunda.Canales and
            self.CanalesDiferenciales == segunda.CanalesDiferenciales and
            self.CanalesIntensidad == segunda.CanalesIntensidad and
            self.OffsetCanales == segunda.OffsetCanales and
            self.Oversampling == segunda.Oversampling and
            self.transformacionTensionIntensidad == segunda.transformacionTensionIntensidad and
            self.transformacionTensionReal == segunda.transformacionTensionReal and
            self.CalcularRMS == segunda.CalcularRMS and
            self.ValoresConsiderarVariacion == segunda.ValoresConsiderarVariacion and

            self.UmbralesEventos == segunda.UmbralesEventos and
            self.TiempoCapturaEventos == segunda.TiempoCapturaEventos and
            self.TiempoCapturaPostEventos == segunda.TiempoCapturaPostEventos and
            self.GrabarEstadoCanales == segunda.GrabarEstadoCanales and

            self.GrabarVariaciones == segunda.GrabarVariaciones and
            self.MilisegundosEntreMedidas == segunda.MilisegundosEntreMedidas and

            self.MilisegundosOnda == segunda.MilisegundosOnda and
            self.MilisegundosBuffer == segunda.MilisegundosBuffer and
            self.nanos_evento == segunda.nanos_evento and
            self.Fecha_evento == segunda.Fecha_evento)
        return esigual


    def ExportarValores_cadena(self):
        # Exporta los valores en el formato cadena: clave=valor; clave2=valor2....
        cadena = ""

        cadena = "ruta_capturas=" + str(self.ruta_capturas)
        cadena += "; uri=" + str(self.uri)
        cadena += "; TipoPlaca=" + str(self.TipoPlaca)
        cadena += "; TipoMedida=" + str(self.TipoMedida)
        cadena += "; ComprimirCapturas=" + str(self.ComprimirCapturas)
        cadena += "; SegundosBuffer=" + str(self.SegundosBuffer)

        cadena += "; Canales=" + str(self.Canales)
        cadena += "; CanalesDiferenciales=" + str(self.CanalesDiferenciales)
        cadena += "; CanalesIntensidad=" + str(self.CanalesIntensidad)
        cadena += "; OffsetCanales=" + str(self.OffsetCanales)
        cadena += "; Oversampling=" + str(self.Oversampling)
        cadena += "; transformacionTensionIntensidad=" + str(self.transformacionTensionIntensidad)
        cadena += "; transformacionTensionReal=" + str(self.transformacionTensionReal)
        cadena += "; CalcularRMS=" + str(self.CalcularRMS)
        cadena += "; ValoresConsiderarVariacion=" + str(self.ValoresConsiderarVariacion)

        cadena += "; UmbralesEventos=" + str(self.UmbralesEventos)
        cadena += "; TiempoCapturaEventos=" + str(self.TiempoCapturaEventos)
        cadena += "; TiempoCapturaPostEventos=" + str(self.TiempoCapturaPostEventos)
        cadena += "; GrabarEstadoCanales=" + str(self.GrabarEstadoCanales)

        cadena += "; GrabarVariaciones=" + str(self.GrabarVariaciones)
        cadena += "; MilisegundosEntreMedidas=" + str(self.MilisegundosEntreMedidas)

        cadena += "; MilisegundosOnda=" + str(self.MilisegundosOnda)
        cadena += "; MilisegundosBuffer=" + str(self.MilisegundosBuffer)

        cadena += "; nanos_evento=" + str(self.nanos_evento)
        cadena += "; Fecha_evento=" + str(self.Fecha_evento)

        return cadena


    def ExportarValores_diccionario(self):
        # Exporta los valores en el formato clave:valor y separados por ";"
        diccionario = {
            "ruta_capturas": self.ruta_capturas,
            "uri": self.uri,
            "TipoPlaca": self.TipoPlaca,
            "TipoMedida": self.TipoMedida,
            "ComprimirCapturas": str(self.ComprimirCapturas),
            "SegundosBuffer": str(self.SegundosBuffer),
            
            # Manejo de listas simples (String.Join)
            "Canales": f"[{', '.join(map(str, self.Canales))}]",
            
            # Manejo de listas anidadas (CanalesDiferenciales)
            # Replicamos el Select anidado con una comprensión de lista
            "CanalesDiferenciales": "[" + ", ".join(
                f"[{','.join(map(str, sublista))}]" for sublista in self.CanalesDiferenciales
            ) + "]",
            
            "CanalesIntensidad": f"[{', '.join(map(str, self.CanalesIntensidad))}]",
            "OffsetCanales": f"[{', '.join(map(str, self.OffsetCanales))}]",
            "Oversampling": str(self.Oversampling),
            "transformacionTensionIntensidad": f"[{', '.join(map(str, self.transformacionTensionIntensidad))}]",
            "transformacionTensionReal": f"[{', '.join(map(str, self.transformacionTensionReal))}]",
            "CalcularRMS": f"[{', '.join(map(str, self.CalcularRMS))}]",
            "ValoresConsiderarVariacion": f"[{', '.join(map(str, self.ValoresConsiderarVariacion))}]",
            
            "UmbralesEventos": f"[{', '.join(map(str, self.UmbralesEventos))}]",
            "TiempoCapturaEventos": str(self.TiempoCapturaEventos),
            "TiempoCapturaPostEventos": str(self.TiempoCapturaPostEventos),
            "GrabarEstadoCanales": str(self.GrabarEstadoCanales),
            
            "GrabarVariaciones": str(self.GrabarVariaciones),
            "MilisegundosEntreMedidas": str(self.MilisegundosEntreMedidas),
            
            "MilisegundosOnda": str(self.MilisegundosOnda),
            "MilisegundosBuffer": str(self.MilisegundosBuffer),
            
            "nanos_evento": str(self.nanos_evento),
            "Fecha_evento": str(self.Fecha_evento)
        }

        return diccionario
    
    
   
    
    

    def Cargar_valores_desde_cadena(self, cadena):
        # Desde una cadena del tipo "clave1= valor; clave2=valor;..." asigno los valores a las variables de la clase
        claves = [c for c in cadena.split(';') if c.strip()]
        
        for clave in claves:
            elem = clave.split('=')
            
            if len(elem) == 2:
                nombre = elem[0].strip()
                valor = elem[1].strip()

                match nombre:
                    case "ruta_capturas":
                        self.ruta_capturas = valor

                    case "uri":
                        self.uri = valor

                    case "TipoPlaca":
                        self.TipoPlaca = valor
                        self.__hay_cambios_tipo_placa()
                        

                    case "TipoMedida":
                        self.TipoMedida = valor
                        

                    case "ComprimirCapturas":
                        self.ComprimirCapturas = eval(valor)

                    case "SegundosBuffer":
                        self.SegundosBuffer = float(valor)
                        

                    case "Canales":
                        self.Canales = eval(valor.replace(' ', '').split()[0])
                        

                    case "CanalesDiferenciales":
                        self.CanalesDiferenciales = eval(valor.replace(' ', '').split()[0])
                        

                    case "CanalesIntensidad":
                        self.CanalesIntensidad = eval(valor.replace(' ', '').split()[0])
                        

                    case "OffsetCanales":
                        self.OffsetCanales = eval(valor.replace(' ', '').split()[0])
                        

                    case "Oversampling":
                        self.Oversampling = int(valor)
                        

                    case "transformacionTensionIntensidad":
                        self.transformacionTensionIntensidad = eval(valor.replace(' ', '').split()[0])
                        

                    case "transformacionTensionReal":
                        self.transformacionTensionReal = eval(valor.replace(' ', '').split()[0])
                        

                    case "CalcularRMS":
                        self.CalcularRMS = eval(valor.replace(' ', '').split()[0])
                        

                    case "ValoresConsiderarVariacion":
                        self.ValoresConsiderarVariacion = eval(valor.replace(' ', '').split()[0])
                        

                    case "UmbralesEventos":
                        self.UmbralesEventos = eval(valor.replace(' ', '').split()[0])
                        

                    case "TiempoCapturaEventos":
                        self.TiempoCapturaEventos = int(valor)
                        

                    case "TiempoCapturaPostEventos":
                        self.TiempoCapturaPostEventos = int(valor)
                        

                    case "GrabarEstadoCanales":
                        self. GrabarEstadoCanales = eval(valor)
                        

                    case "GrabarVariaciones":
                        self.GrabarVariaciones = eval(valor)
                        

                    case "MilisegundosEntreMedidas":
                        self.MilisegundosEntreMedidas = int(valor)
                        

                    case "MilisegundosOnda":
                        self.MilisegundosOnda = int(valor)
                        

                    case "MilisegundosBuffer":
                        self.MilisegundosBuffer = int(valor)
                        

                    case "nanos_evento":
                        self.nanos_evento = float(valor)
                        

                    case "Fecha_evento":
                        self.Fecha_evento = valor
                        



    def LeerArchivoConfiguracion(self, archivo):
        """ Lee los parámetros de configuración desde el archivo    
        Leo todos los parámetros auqnue algunos no sean de aplicación. Por ejemplo aunque vaya a hacer una medida
        de eventos leo los parámetros de medidas continuas"""

        config = ConfigParser()
        config.read(archivo)

        # Parametros generales de la aplicación
        self.ruta_capturas = config.get('APLICACION', 'ruta_capturas')
        self.uri = config.get('APLICACION', 'uri')
        self.TipoPlaca = config.get('APLICACION', 'TipoPlaca')
        self.__hay_cambios_tipo_placa()
        self.TipoMedida = config.get('APLICACION', 'TipoMedida')
        self.ComprimirCapturas = config.getboolean('APLICACION', 'ComprimirCapturas')
        self.SegundosBuffer = config.getfloat('APLICACION', 'SegundosBuffer')
        
        # Parametros generales para medidas
        cadena = config.get('MEDIDAS', 'Canales')
        self.Canales = eval(cadena.replace(' ', '').split()[0])
        cadena = config.get('MEDIDAS', 'CanalesDiferenciales')
        self.CanalesDiferenciales = eval(cadena.replace(' ', '').split()[0])
        cadena = config.get('MEDIDAS', 'CanalesIntensidad')
        self.CanalesIntensidad = eval(cadena.replace(' ', '').split()[0])
        cadena = config.get('MEDIDAS', 'OffsetCanales')
        self.OffsetCanales = eval(cadena.replace(' ', '').split()[0])
        self.Oversampling = config.getint('MEDIDAS', 'Oversampling')
        cadena = config.get('MEDIDAS', 'transformacionTensionIntensidad')
        self.transformacionTensionIntensidad = eval(cadena.replace(' ', '').split()[0])
        cadena = config.get('MEDIDAS', 'transformacionTensionReal')
        self.transformacionTensionReal = eval(cadena.replace(' ', '').split()[0])
        cadena = config.get('MEDIDAS', 'CalcularRMS')
        self.CalcularRMS = eval(cadena.replace(' ', '').split()[0])
        cadena = config.get('MEDIDAS', 'ValoresConsiderarVariacion')
        self.ValoresConsiderarVariacion = eval(cadena.replace(' ', '').split()[0])
        # Parametros para medidas de eventos
        cadena = config.get('MEDIDAS_EVENTOS', 'UmbralesEventos')
        self.UmbralesEventos = eval(cadena.replace(' ', '').split()[0])
        self.TiempoCapturaEventos = config.getint('MEDIDAS_EVENTOS', 'TiempoCapturaEventos')
        self.TiempoCapturaPostEventos = config.getint('MEDIDAS_EVENTOS', 'TiempoCapturaPostEventos')
        self.GrabarEstadoCanales = config.getboolean('MEDIDAS_EVENTOS', 'GrabarEstadoCanales')
        # Parametros para medidas continuas
        self.GrabarVariaciones = config.getboolean('MEDIDAS_CONTINUA', 'GrabarVariaciones')
        self.MilisegundosEntreMedidas = config.getint('MEDIDAS_CONTINUA', 'MilisegundosEntreMedidas')
        # Parametros para medidas de PseudoOsciloscopio
        self.MilisegundosOnda = config.getint('PSEUDO_OSCILOSCOPIO', 'MilisegundosOnda')
        self.MilisegundosBuffer = config.getint('PSEUDO_OSCILOSCOPIO', 'MilisegundosBuffer')
        
        
    
    
    def Cargar_valores_desde_diccionario(self, dict):
        """ Lee los parámetros de configuración desde un diccionario    
        Leo todos los parámetros aunque algunos no sean de aplicación. Por ejemplo aunque vaya a hacer una medida
        de eventos leo los parámetros de medidas continuas"""
        # Parametros generales de la aplicación
        self.ruta_capturas = dict["ruta_capturas"]
        self.uri = dict["uri"]
        self.TipoPlaca = dict["TipoPlaca"]
        self.__hay_cambios_tipo_placa()
        self.TipoMedida = dict["TipoMedida"]
        self.ComprimirCapturas = eval(dict["ComprimirCapturas"])
        self.SegundosBuffer = float(dict["SegundosBuffer"])
        # Parametros generales para medidas
        self.Canales = eval(dict["Canales"].replace(' ', '').split()[0])
        self.CanalesDiferenciales = eval(dict["CanalesDiferenciales"].replace(' ', '').split()[0])
        self.CanalesIntensidad = eval(dict["CanalesIntensidad"].replace(' ', '').split()[0])
        self.OffsetCanales = eval(dict["OffsetCanales"].replace(' ', '').split()[0])
        self.Oversampling = int(dict["Oversampling"])
        self.transformacionTensionIntensidad = eval(dict["transformacionTensionIntensidad"].replace(' ', '').split()[0])
        self.transformacionTensionReal = eval(dict["transformacionTensionReal"].replace(' ', '').split()[0])
        self.CalcularRMS = eval(dict["CalcularRMS"].replace(' ', '').split()[0])
        self.ValoresConsiderarVariacion = eval(dict["ValoresConsiderarVariacion"].replace(' ', '').split()[0])
        # Parametros para medidas de eventos
        self.UmbralesEventos = eval(dict["UmbralesEventos"].replace(' ', '').split()[0])
        self.TiempoCapturaEventos = int(dict["TiempoCapturaEventos"])
        self.TiempoCapturaPostEventos = int(dict["TiempoCapturaPostEventos"])
        self. GrabarEstadoCanales = eval(dict["GrabarEstadoCanales"])
        # Parametros para medidas continuas
        self.GrabarVariaciones = eval(dict["GrabarVariaciones"])
        self.MilisegundosEntreMedidas = int(dict["MilisegundosEntreMedidas"])
        self.MilisegundosOnda = int(dict["MilisegundosOnda"])
        self.MilisegundosBuffer = int(dict["MilisegundosBuffer"])
        # Parametros para medidas de PseudoOsciloscopio
        self.nanos_evento = float(dict["nanos_evento"])
        self.Fecha_evento = dict["Fecha_evento"]

        
        
        
