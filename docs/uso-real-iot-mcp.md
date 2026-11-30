# Uso de Real-IOT MCP

La herramienta conserva el análisis local y consulta Real-IOT opcionalmente para los **transformadores de poder pendientes**. En la revisión actual son los 77 casos originales. La exploración de 2.744 registros quedó fuera del alcance vigente por indicación del usuario.

## Requisitos en macOS, Linux y Windows

- .NET SDK 10.0.401 o una versión admitida por `global.json` para ejecutar desde el código. Para una distribución publicada como DLL basta el runtime .NET 10.
- Acceso HTTPS a Real-IOT y una cuenta autorizada al contexto `CGE Tx`.
- Un navegador para el consentimiento inicial y el puerto local `52847` disponible.
- macOS: Llavero del usuario desbloqueado. No se requiere instalar otro gestor de secretos.
- Windows: perfil del usuario disponible. Las credenciales se cifran con DPAPI para ese usuario, en `%LOCALAPPDATA%/Vertice/Equipos.Referencias/RealIot/`.
- Linux: `secret-tool` y un servicio Secret Service, por ejemplo GNOME Keyring, activo y desbloqueado en la sesión D-Bus del usuario. En Debian/Ubuntu el paquete de la herramienta es `libsecret-tools`; en Fedora, `libsecret`. `xdg-open` permite abrir el navegador automáticamente; si falta, se puede abrir la URL impresa manualmente.

Los ejemplos siguientes se ejecutan desde la raíz del repositorio y usan los mismos argumentos en los tres sistemas. No es necesario instalar Excel.

## Registro y autorización inicial

```sh
dotnet run --project src/Equipos.Referencias -- mcp login
```

La aplicación descubre los metadatos OAuth publicados por el MCP, registra automáticamente el cliente **Equipos Referencias** y abre el navegador. Inicia sesión en Real-IOT y autoriza la lectura `scada.read`. El navegador vuelve a `http://127.0.0.1:52847/callback/`; regresa a la terminal y espera el mensaje `MCP autorizado`.

No tienes que copiar un token ni registrar manualmente un client_id. La conexión de esta aplicación es independiente de la conexión de Real-IOT que tenga el asistente: registrar el MCP en el asistente no autoriza automáticamente esta consola.

El SDK oficial de MCP realiza el flujo Authorization Code con PKCE S256 y comprueba `state` y el emisor cuando éste se devuelve. El registro del cliente, access token y refresh token se guardan en el almacén del sistema indicado arriba. No se guardan en el repositorio, la planilla, la auditoría ni los argumentos del comando. Se renuevan automáticamente en ejecuciones posteriores, mientras la autorización siga vigente.

El consentimiento dispone de cinco minutos. Si se cancela o caduca, vuelve a ejecutar `mcp login`. Si la URL no se abre automáticamente, ábrela en un navegador del mismo equipo. El retorno debe llegar al proceso de consola que sigue esperando.

La conexión envía los cuerpos con `Content-Length`, porque el IIS de Real-IOT no responde a los POST enviados por bloques (`chunked`). Para el registro nativo se usa el método público `none` cuando es el único anunciado por el servidor, corrigiendo el valor `client_secret_post` que solicita el SDK 2.4. El flujo sigue usando PKCE; no requiere un secreto de cliente. Si la conexión falla, el diagnóstico muestra el estado HTTP o el tiempo de espera y la ruta, sin cuerpos, tokens ni parámetros OAuth.

La URL del navegador también conserva la consulta del endpoint de autorización publicado (en Real-IOT, `route=authorize`). El SDK 2.4 la reemplaza al agregar los parámetros OAuth; la capa de compatibilidad recupera esos parámetros del descubrimiento y conserva los valores generados de `state`, PKCE y retorno. Si quedó abierta una ejecución anterior con una URL sin `route`, cancélala con Ctrl+C y vuelve a ejecutar `mcp login`; utiliza la nueva URL.

## Ejecutar la revisión

```sh
dotnet run --project src/Equipos.Referencias -- revision.xlsx reference.json . test.mcp.referencias.xlsx --real-iot
```

La salida se crea en `test.mcp.referencias.xlsx`. El original no se sobrescribe. Debes usar como entrada una revisión con AX vacía, no una salida anterior que ya tenga observaciones. Tampoco se sobrescribe un archivo de salida existente.

Con el filtro de fecha existente:

```sh
dotnet run --project src/Equipos.Referencias -- revision.xlsx reference.json . test.mcp.filtrado.referencias.xlsx --real-iot --filtrar-fecha-2017
```

El filtro de 2017 afecta a los equipos de las planillas locales. No se aplica a fechas planificadas ni a fechas de cambio de estado de Real-IOT: no son fechas de entrada en operación. La evidencia local de un equipo excluido por fecha sigue evitando diagnosticarlo como ausente.

Sin `--real-iot`, la herramienta se comporta como antes y mantiene la respuesta `Pendiente consulta en Real-IOT` en los casos correspondientes.

## Qué se consulta y qué se escribe

Sólo se consulta cuando las reglas anteriores no resuelven la fila y se cumplen las condiciones de `pendingRealIot`: referencia disponible, Terreno igual a cero, material incluido en `pendingLookupMaterials` —actualmente sólo Transformadores de poder— y ausencia de evidencia local.

La carga de datos del MCP está separada de las reglas. La regla `realIot` recibe esa evidencia, se ejecuta antes de `pendingRealIot` y no hace peticiones de red ni escribe el Excel.

Primero se busca el nombre de Grupo y se comprueban instalación y familia. Si no hay coincidencia exacta, se contrasta el inventario paginado de los tipos correspondientes, normalizando espacios y probando únicamente las variantes configuradas. No se cambian tensiones, potencia ni números, y se comprueba la correspondencia entre los prefijos T2D/T3D y los tipos de equipo derivados de sus trabajos. Para el prefijo genérico TRANSFORMADOR DE PODER se contemplan las variantes T2D y T3D; no se supone que todo transformador sea 2D.

Los tipos de trabajo se obtienen del catálogo y se consideran sólo los configurados de Infotécnica 2026. Se cargan todas sus páginas y se enlazan por EQUI_ID. Los IDs de tipos de equipo se deducen de los equipos devueltos por esos trabajos; no se fijan IDs del contexto como constantes del código. La paginación, el contexto y la cabecera se verifican antes de generar texto.

| Estado | Texto de AX |
| --- | --- |
| Por Eliminar | Nombre (No incluido y marcado para eliminar, Motivo: motivo) |
| Pendiente Revisión | Nombre (No incluido, pendiente de validación en terreno, Motivo: motivo) |
| Excluidos 7T | Nombre (No incluido, Motivo: motivo) |
| Cualquier otro estado informado | Sólo el nombre del equipo, sin estado ni motivo |
| Equipo identificado sin trabajo Infotécnica 2026 | AX vacía |

Se retiran del motivo las líneas que empiezan con `Fuente:`, sin distinguir mayúsculas ni espacios iniciales. Se conserva el resto del texto informado por Real-IOT.

Ejemplo de Alameda:

```text
T2D S/E ALAMEDA 66/15 kV 30MVA +UR (No incluido y marcado para eliminar, Motivo: EQUIPO NO EXISTE)
```

Penco y Tierra Amarilla, con trabajos verificados en estados `En Revisión PMO Regulatorio` y `En Recepción PMO`, respectivamente, muestran sólo el nombre del equipo, aunque su motivo esté vacío. Los equipos identificados sin trabajo 2026 quedan registrados como `SkippedNoWork` en la auditoría, sin texto en AX y sin ejecutar una regla posterior que vuelva a escribir el diagnóstico pendiente. No se cuentan como respuestas resueltas.

Si no hay equipo verificable, hay varios candidatos o trabajos, falta el estado, falta el motivo para uno de los tres estados con texto detallado o falla una consulta de la fila, se mantiene la observación pendiente. No se inventa una causa ni se elige el trabajo más reciente. Los fallos al conectar o cargar el catálogo inicial detienen la ejecución sin generar una planilla de resultados. Las consultas se espacian y se reintentan de forma limitada ante límites temporales del servidor.

## Auditoría

Con `--real-iot` se genera además `test.mcp.referencias.real-iot.audit.json`. Contiene el hash de la entrada, contexto, fecha UTC, fila, resultado de la consulta, IDs de equipos y trabajos, estado, motivo limpio, versión de cabecera y texto generado. No contiene credenciales. Permite distinguir una fila no encontrada por nombre de una consulta fallida o una coincidencia ambigua.

El número de filas consultadas y resueltas aparece en la terminal. La auditoría y las planillas de prueba están excluidas de Git.

## Contextos y configuración

```sh
dotnet run --project src/Equipos.Referencias -- mcp contextos
dotnet run --project src/Equipos.Referencias -- mcp logout
```

`contextos` lista todos los contextos autorizados, sin combinar sus datos. La revisión selecciona por nombre `contextName` y falla si no es único o no está autorizado. `logout` elimina únicamente las credenciales locales de esta aplicación; la revocación de la autorización en el servidor se gestiona por separado en Real-IOT.

La configuración no secreta está en `src/Equipos.Referencias/real-iot.json`. Define servidor, contexto, callback, ritmo de consultas, nombres de tipos 2026, prefijos compatibles con cada tipo, variantes de nombre y textos por estado. Puedes usar otro archivo:

```sh
dotnet run --project src/Equipos.Referencias -- mcp login --real-iot-config mi-real-iot.json
dotnet run --project src/Equipos.Referencias -- revision.xlsx reference.json . test.mcp.referencias.xlsx --real-iot --real-iot-config mi-real-iot.json
```

En los comandos `mcp`, la ruta de configuración relativa se resuelve desde el directorio actual; al procesar una revisión, desde el directorio base recibido. Si cambias el servidor o el callback, ejecuta nuevamente `mcp login`: las credenciales se separan por ambos valores. Cambiar el contexto no mezcla consultas ni modifica los permisos otorgados por Real-IOT.

En Linux sin escritorio, debes disponer igualmente de Secret Service y una sesión D-Bus. Para consentir desde otro equipo mediante SSH, configura un túnel del puerto de retorno hacia la máquina donde corre el comando, por ejemplo `ssh -L 52847:127.0.0.1:52847 usuario@servidor`, y abre allí la URL mostrada. Sin ese retorno y un almacén de secretos disponible no se puede completar el login. No se incluye una alternativa que guarde tokens en texto plano.

## Distribución y pruebas

Para generar una carpeta con DLL portable entre los tres sistemas, con runtime .NET 10 instalado en destino:

```sh
dotnet publish src/Equipos.Referencias -c Release --self-contained false -p:UseAppHost=false -o dist/Equipos.Referencias
dotnet dist/Equipos.Referencias/Equipos.Referencias.dll mcp login
```

Las rutas de los libros siguen dependiendo del directorio base recibido. Los JSON de configuración se copian a la carpeta publicada.

```sh
dotnet build src/Equipos.sln
dotnet run --project src/Equipos.Referencias.Pruebas
```

Las pruebas normales no necesitan cuenta ni red: verifican reglas, familias, paginación, ambigüedades y un flujo OAuth/MCP simulado, incluido el registro inicial y la renovación después de reiniciar la caché. Para verificar el almacén nativo con un secreto ficticio que se elimina al terminar:

```sh
dotnet run --project src/Equipos.Referencias.Pruebas -- --native-secrets
```

Se incluye una matriz de CI para macOS, Ubuntu y Windows. En esta sesión se ejecutaron las pruebas en macOS, incluido el Llavero; no se ejecutó aquí la matriz remota. La primera autorización real de la aplicación debe completarla el usuario con `mcp login`.

Referencias técnicas: [SDK oficial de MCP para C#](https://github.com/modelcontextprotocol/csharp-sdk), [opciones OAuth](https://csharp.sdk.modelcontextprotocol.io/v2/api/ModelContextProtocol.Authentication.ClientOAuthOptions.html), [persistencia de tokens y registro](https://csharp.sdk.modelcontextprotocol.io/v2/api/ModelContextProtocol.Authentication.TokenContainer.html).
