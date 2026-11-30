# Uso de ValidadorObsPMOReg

Esta herramienta de consola C# revisa equipos informados en planillas de instalaciones y genera observaciones en la columna **AX** de una copia del libro de revisión. Opcionalmente consulta Real-IOT mediante MCP para resolver transformadores de poder pendientes.

Repositorio: https://github.com/VerticeChile/ValidadorObsPMOReg

## Requisitos y archivos

- Ejecutar los ejemplos desde la raíz del repositorio. Los comandos son iguales en macOS, Linux y Windows.
- Usar .NET SDK **10.0.401**, o una versión admitida por `global.json`. No se necesita Excel instalado.
- `revision.xlsx`: entrada original, con la hoja `Analisis Original` y la columna AX de resultados vacía.
- `reference.json`: diccionario de nombres de instalación a rutas relativas de sus planillas, por ejemplo `"S/E ALAMEDA": "data/SE_ALAMEDA_7T.xlsx"`. Un valor vacío indica una referencia no resuelta.
- `data/`: planillas de instalaciones. Resolver sus rutas desde el directorio base recibido por el comando.
- `docs/`: criterios, requerimientos y documentación de uso.

## Ejecución local

```sh
dotnet run --project src/Equipos.Referencias -- revision.xlsx reference.json . test.local.referencias.xlsx
```

La forma general del comando es:

```text
Equipos.Referencias <revision.xlsx> <reference.json> <directorio-base> [salida.xlsx] [criterios.json] [--filtrar-fecha-2017] [--real-iot] [--real-iot-config archivo.json]
```

Las rutas relativas de entrada, referencias, salida y criterios se resuelven respecto al directorio base, que aquí es `.`. Si se omite la salida, se crea `<nombre-entrada>.referencias.xlsx` junto a la entrada. Para indicar otro archivo de criterios, se debe proporcionar primero el cuarto argumento de salida.

El programa rechaza una salida existente y una revisión cuya columna AX ya tenga contenido. Para repetir una ejecución, elegir otro nombre de salida y utilizar otra vez la entrada original. No borrar resultados anteriores ni limpiar AX del original automáticamente.

La salida conserva las demás partes del libro y modifica la hoja de análisis de la copia. La terminal informa registros, candidatos, excluidos, coincidencias, diagnósticos, filas sin respuesta y referencias faltantes.

### Filtro por entrada en operación

```sh
dotnet run --project src/Equipos.Referencias -- revision.xlsx reference.json . test.filtrado.referencias.xlsx --filtrar-fecha-2017
```

El filtro está desactivado por defecto. Al activarlo, omite de los equipos reportados aquellos con fecha posterior al **31 de diciembre de 2017**; conserva el día del corte y los equipos sin fecha reconocible. Si todos los equipos encontrados quedan excluidos, la observación queda vacía. La evidencia local completa sigue evitando declarar ausente un equipo excluido por fecha. Este filtro no se aplica a fechas planificadas o cambios de estado de Real-IOT.

## Real-IOT MCP

### Primera autorización

```sh
dotnet run --project src/Equipos.Referencias -- mcp login
```

El comando registra el cliente automáticamente, abre el navegador y espera hasta cinco minutos el consentimiento de lectura `scada.read`. Mantenerlo ejecutándose mientras se inicia sesión y se autoriza. El retorno llega a `http://127.0.0.1:52847/callback/`; el proceso debe terminar mostrando **MCP autorizado**. La conexión del asistente al MCP es independiente de la autorización de esta consola.

Las credenciales se guardan en el Llavero de macOS, cifradas con DPAPI del usuario en Windows, o en Secret Service en Linux. Linux requiere `secret-tool` y una sesión D-Bus con el llavero desbloqueado; en Debian/Ubuntu el paquete es `libsecret-tools`. No guardar códigos OAuth, tokens, credenciales ni URLs de callback en archivos del repositorio.

Si vence el plazo, cancelar y ejecutar `mcp login` nuevamente. Utilizar la URL nueva del intento vigente. Si no se puede abrir el navegador, usar manualmente la URL que imprime el comando en un navegador que pueda alcanzar el callback del proceso. Para conexiones SSH, consultar la guía de uso.

### Generar observaciones con consultas remotas

```sh
dotnet run --project src/Equipos.Referencias -- revision.xlsx reference.json . test.mcp.referencias.xlsx --real-iot
```

Puede combinarse con `--filtrar-fecha-2017`. Sin `--real-iot`, no se realizan consultas remotas y se conserva el diagnóstico pendiente cuando corresponde.

Con la opción se genera también `test.mcp.referencias.real-iot.audit.json`, con filas consultadas, decisiones, contexto, IDs, estados, motivos limpios y hash de entrada. Revisar esta auditoría para distinguir falta de coincidencia, ambigüedad y error de consulta. Un fallo no demuestra ausencia de un equipo.

Otros comandos:

```sh
dotnet run --project src/Equipos.Referencias -- mcp contextos
dotnet run --project src/Equipos.Referencias -- mcp logout
dotnet run --project src/Equipos.Referencias -- --help
```

`logout` elimina las credenciales locales; no revoca la autorización en el servidor. La configuración predeterminada selecciona **CGE Tx** por nombre. No mezclar datos de contextos distintos.

La configuración está en `src/Equipos.Referencias/real-iot.json`. Para usar otra, agregar `--real-iot-config archivo.json`; al revisar una planilla requiere además `--real-iot`. En los comandos `mcp`, esa ruta relativa se resuelve desde el directorio actual; en una revisión, desde el directorio base recibido. Cambiar servidor o callback requiere otra autorización.

## Criterios de análisis que deben conservarse

- Procesar `Analisis Original`. Los candidatos tienen `Observación Antumanque` (AK) con texto no vacío y distinto de `Sin Observación`, según `candidate-criteria.json`.
- Relacionar instalación y planilla mediante `reference.json`. No inventar equivalencias para referencias vacías.
- Para barras, relacionar grupo y patio mediante la tensión explícita o la letra de tensión documentada. Compartir tensión no identifica una barra concreta.
- Para los demás equipos, relacionar el grupo con `Nombre_Pano_Activos`, respetando la familia del material.
- Leer la entrada en operación buscando el título del parámetro y su valor correspondiente; no asumir una posición fija común a todos los equipos. Agrupar los registros por fecha para generar la observación.
- Ejecutar las reglas en el orden de `review-rules.json`. La primera que devuelve una observación termina el análisis de esa fila; si ninguna aplica, AX queda vacía.
- Consultar Real-IOT sólo cuando el resultado local sea pendiente y se cumplan las condiciones configuradas: referencia disponible, Terreno cero, material habilitado y sin evidencia local. Actualmente sólo se habilitan **Transformadores de poder**; los **77 casos** son una referencia de la revisión original, no un límite fijo ni una lista codificada. El análisis exploratorio de 2.744 registros no amplía ese alcance.
- Buscar primero por nombre; después aplicar las variantes configuradas y normalización de espacios. No cambiar potencia, tensiones, números ni cantidad de devanados para forzar una coincidencia.
- Considerar sólo trabajos de los tipos configurados de **Infotécnica 2026**, completar su paginación y verificar contexto, equipo y cabecera. No elegir un trabajo por el año de su fecha planificada ni sustituirlo por levantamientos anteriores.
- Generar las respuestas acordadas para `Por Eliminar`, `Pendiente Revisión` y `Excluidos 7T`, retirando del motivo las líneas que comienzan con `Fuente:`. Para cualquier otro estado informado, mostrar sólo el nombre del equipo, aunque no haya motivo. Si el equipo está identificado y no tiene trabajo 2026, dejar AX vacía y detener las reglas de la fila. Ante ambigüedad, consulta fallida, estado vacío o falta de motivo en los tres estados con texto detallado, conservar el diagnóstico pendiente.
- La conexión MCP es de sólo lectura: no modificar equipos, trabajos ni estados de Real-IOT.

## Mantenimiento y validación

Mantener separadas las responsabilidades: `ReviewReader` y `ReferenceReader` leen; `RealIotReader` obtiene evidencia remota; las reglas reciben datos y devuelven `Observation?`; `ExcelOutput` escribe la copia. Las reglas no deben consultar la red ni modificar el libro. Preferir funciones puras y configuraciones de datos para criterios, orden de reglas, familias, variantes y respuestas.

```sh
dotnet restore src/Equipos.sln --locked-mode
dotnet build src/Equipos.sln --no-restore --configuration Release
dotnet run --project src/Equipos.Referencias.Pruebas --configuration Release
```

Las pruebas normales utilizan un servidor MCP simulado y no requieren una cuenta. Para comprobar el almacén nativo con un secreto ficticio que se elimina al finalizar y el retorno OAuth local:

```sh
dotnet run --project src/Equipos.Referencias.Pruebas --configuration Release -- --native-secrets
```

Al verificar resultados reales, generar siempre un archivo nuevo y revisar AX junto con la auditoría, cuando corresponda. No incorporar a Git planillas de prueba, auditorías, `bin/`, `obj/`, `dist/`, archivos `.zip` ni credenciales. Respetar `.gitignore` y las exclusiones locales existentes.

Documentación complementaria: [descripción de las reglas](src/README.md), [guía de Real-IOT MCP y distribución portable](docs/uso-real-iot-mcp.md) y [requerimiento de consulta](docs/requerimiento-consulta-real-iot.md).
