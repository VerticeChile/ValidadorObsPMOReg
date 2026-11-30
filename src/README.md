# Referencias de equipos

Requiere .NET SDK 10.0.401 (o una versión admitida por `global.json`).

```sh
dotnet run --project src/Equipos.Referencias -- revision.xlsx reference.json "$PWD"
```

Argumentos: libro de revisión, archivo JSON de referencias, directorio base y, opcionalmente, ruta de salida. Las rutas relativas se resuelven con el directorio base. Por defecto se crea `revision.referencias.xlsx` junto al archivo de entrada; el programa no sobrescribe un archivo existente ni una columna AX que ya tenga contenido.

El filtro de fecha está desactivado por defecto. Agregar `--filtrar-fecha-2017` omite los equipos con entrada en operación posterior a `2017-12-31`, antes de ejecutar las reglas y agrupar las fechas. Se conserva el día del corte, así como los equipos sin fecha reconocible. Si todos los equipos de una fila quedan excluidos, AX queda vacía.

```sh
dotnet run --project src/Equipos.Referencias -- test.xlsx reference.json "$PWD" test.filtrado.referencias.xlsx --filtrar-fecha-2017
```

Se procesan los registros del bloque Z:AB de `Analisis Original` cuya columna AK (`Observación Antumanque`) contiene texto distinto de `Sin Observación`. Las observaciones vacías no son candidatas. Se busca la familia del material. Para equipos distintos de barras se compara el grupo con `Nombre_Pano_Activos`. Para barras se infiere el rango de tensión desde la letra del paño según el anexo de criterios, o se usa la tensión explícita del patio; se consideran candidatas las barras cuyo patio indica una tensión comprendida en ese rango. No se atribuye a un paño una barra concreta solamente por compartir tensión. Para otros materiales no se mezclan paños distintos por compartir tensión. Si no hay coincidencias verificables, las reglas de diagnóstico pueden generar una respuesta; si ninguna regla aplica, AX queda vacía. Si falta la referencia o el archivo, AX informa el motivo. Los equipos encontrados se agrupan por fecha de entrada en operación: el programa identifica el parámetro por su título y lee el `ValorParam_n` correspondiente. Las fechas vacías, no reconocidas o contradictorias se indican explícitamente. Una fila sin nombre se identifica como tal y se cuenta como registro de la planilla.

La salida modifica únicamente la hoja de análisis dentro de una copia del libro; las demás partes del archivo se preservan. Los resultados por tensión son candidatos para revisión y pueden aparecer en más de una fila de análisis.

## Extender las reglas

Los campos y los criterios de selección se definen en `Equipos.Referencias/candidate-criteria.json`; todos deben cumplirse antes de aplicar reglas. Cada campo declara columna, fila y texto de encabezado. Los operadores admitidos son `notEmpty`, `equals` y `notEquals`; las comparaciones ignoran mayúsculas, tildes y signos. Para agregar un criterio con estos operadores basta editar el JSON. Opcionalmente se puede pasar un quinto argumento con la ruta de otra configuración (tras indicar la ruta de salida como cuarto argumento). Las reglas son funciones `RuleContext -> Observation?`: devuelven una observación para terminar el análisis de la fila o `null` para que se ejecute la siguiente. Se registran en `ReviewRules` y su orden se configura en `review-rules.json`. Las reglas reciben datos ya leídos y no modifican el libro; `ReviewReader` y `ReferenceReader` se ocupan de las entradas y `ExcelOutput` de la salida.

Para ejecutar las comprobaciones del encadenamiento y el caso de barras:

```sh
dotnet run --project src/Equipos.Referencias.Pruebas
```

## Reglas de respuesta

El orden de ejecución se define en `Equipos.Referencias/review-rules.json`. Cada regla está en su propio archivo dentro de `Rules` y devuelve una observación o cede a la siguiente. Las reglas disponibles son:

1. `missingReference`: informa si falta la referencia o el archivo.
2. `commentIdentification`: recupera el nombre y el ID indicado en `Comentario` cuando faltan `ID_ACTIVOS`, `Nombre_ACTIVOS` y paño. Comprueba instalación, familia y código completo del paño; admite sufijos de equipo separados por guion. No interpreta el ID del comentario como ID de Activos ni acredita una consulta externa.
3. `quantityDifference`: si la observación es `Sobra Equipo en Terreno`, Terreno supera al 7T original y la cantidad encontrada coincide con Terreno, solicita confirmar con Terreno si hay alguna eliminación.
4. `reportEquipment`: detalla los equipos encontrados y los agrupa por fecha.
5. `realIot`: con `--real-iot`, usa evidencia obtenida por MCP para responder los transformadores pendientes. Para los tres estados configurados genera el texto detallado; para otros estados informados muestra sólo el nombre. Un equipo identificado sin trabajo 2026 deja AX vacía y detiene las reglas. La regla no hace consultas de red.
6. `pendingRealIot`: para materiales configurados en `pendingLookupMaterials`, si Terreno es cero y no hay evidencia local, deja pendiente la consulta en Real-IOT. No realiza consultas a ese sistema.
7. `notFound`: para búsquedas por paño o tensión que no encuentran evidencia y tienen Terreno cero, solicita confirmación zonal. «Nuestros registros» se refiere únicamente a la planilla local de referencia.

Los campos `cantidad7T` y `cantidadTerreno` se leen de las columnas declaradas en `candidate-criteria.json`. Las equivalencias de familias se declaran en `materialFamilies` de `review-rules.json`. Actualmente se relaciona `Transformadores de poder` con `transformadores_2d` y `transformadores_3d` para reconocer su familia; los equipos distintos de barras continúan vinculándose por paño.

El filtro de 2017 se aplica a los equipos que se incluirán en las observaciones. Las reglas de ausencia consultan la evidencia completa, por lo que un equipo encontrado pero excluido por fecha no se declara inexistente. Si todos sus registros son posteriores al corte, la fila queda sin respuesta. La identificación en comentarios también respeta ese filtro.

## Consulta opcional mediante Real-IOT MCP

La integración está disponible en macOS, Linux y Windows. Primero autoriza esta aplicación y después activa la consulta al ejecutar la revisión:

```sh
dotnet run --project src/Equipos.Referencias -- mcp login
dotnet run --project src/Equipos.Referencias -- revision.xlsx reference.json . test.mcp.referencias.xlsx --real-iot
```

Consulta la [guía de registro, credenciales por sistema, configuración y auditoría](../docs/uso-real-iot-mcp.md). El alcance vigente se mantiene en los 77 transformadores de poder. Sin la opción, el análisis local no cambia.
