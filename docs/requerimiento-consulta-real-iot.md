# Consulta de Real-IOT para resolver observaciones de equipos

Fecha: 2026-11-30. Estado: integración implementada como opción `--real-iot`; primera autorización real a cargo del usuario. Ver [guía de uso y registro](uso-real-iot-mcp.md).

## Objetivo

Completar las observaciones de la hoja `Analisis Original` cuando la consulta local a las planillas de referencia no permite resolver un equipo. Buscar el equipo en Real-IOT, consultar sus trabajos y generar una respuesta final según el estado del trabajo y el motivo registrado.

La respuesta se escribe en AX de la planilla de resultados. Debe describir el resultado, sin explicaciones sobre el procesamiento ni instrucciones internas.

## Mecanismo de conexión requerido

**La herramienta de consola C# debe utilizar Real MCP —el servidor MCP de Real-IOT— como mecanismo de conexión.** La integración debe consumir sus herramientas de consulta para buscar equipos, obtener trabajos y leer los motivos de cambio de estado.

Servidor configurado y consultado durante el análisis: `https://real-iot.cl/data/interfaces/mcp/mcp.php`.

La conexión será de solo lectura. La herramienta no debe cambiar equipos, trabajos, estados ni observaciones de Real-IOT.

La conexión disponible en la sesión del asistente permitió validar las consultas. La consola usa su propio registro OAuth con PKCE y almacén de credenciales por sistema operativo; no hereda la sesión del asistente. El usuario debe completar el consentimiento inicial mediante `mcp login`.

## Flujo de consulta acordado

1. Consultar `listar_contextos` y seleccionar por nombre el contexto autorizado. Para este proyecto se está utilizando `CGE Tx`; su ID devuelto durante el análisis fue `24`.
2. La primera búsqueda del equipo será por su nombre mediante `buscar_equipos`, usando el argumento `codigo` y el contexto seleccionado. Si no hay coincidencia exacta, aplicar la normalización de espacios descrita más abajo.
3. Comprobar la correspondencia del resultado con el nombre, instalación y tipo del equipo buscado. No confundir IDs de Activos, SQL o comentarios con `EQUI_ID`.
4. Con el `EQUI_ID` encontrado, consultar sus trabajos mediante `buscar_trabajos`, pasando `equipo_id` y el mismo contexto. **El trabajo aplicable debe ser de Infotécnica 2026**, según su tipo de trabajo. Obtener los tipos vigentes del catálogo; no seleccionar por el año de la fecha planificada ni utilizar trabajos de levantamientos anteriores como sustitutos. Completar la paginación de los resultados aplicables.
5. Obtener la cabecera del trabajo seleccionado mediante `obtener_trabajo` para leer su estado y `TRAB_OBSERVACIONESULTCAMBIO`.
6. Limpiar el motivo y generar el texto correspondiente al estado.

Se debe recorrer la paginación hasta completar la búsqueda antes de afirmar que no hay resultados o que una coincidencia es única. Una consulta incompleta, fallida o no autorizada no equivale a ausencia del equipo.

En el caso validado, el motivo se obtuvo directamente de la cabecera. No fue necesario consultar movimientos; el trabajo no tenía movimientos disponibles mediante el MCP.

## Normalización de nombres y restricciones de coincidencia

Regla confirmada: si la búsqueda exacta no obtiene una coincidencia, intentar la equivalencia eliminando espacios en el tramo numérico del nombre, sin cambiar sus valores técnicos. Por ejemplo, `154/66 KV` y `154/66KV` no deben considerarse distintos por ese espacio. Aplicar la comparación a ambos nombres, el buscado y los candidatos; no asumir que el servidor normaliza automáticamente el argumento `codigo`.

La normalización de espacios no permite cambiar potencia, tensiones, cantidad de devanados ni número del equipo. Un transformador de `5 MVA` no es una coincidencia del transformador buscado de `2 MVA`, aunque esté en la misma instalación y tenga las mismas tensiones. Un nombre que no indique el número de equipo puede dejar varios candidatos válidos: no elegir uno automáticamente.

Como variante de búsqueda se probó reemplazar el prefijo `TRANSFORMADOR DE PODER` por `T2D`, conservando instalación, tensiones y potencia. Esta prueba no establece que todos los transformadores de poder sean 2D; la selección de siglas debe respetar el tipo documentado y quedar configurable al implementarse.

### Caso explorado: CHOCALAN, 2 MVA

Nombre original: `TRANSFORMADOR DE PODER CHOCALAN 66/13.2 KV 2MVA` (fila 2335, equipo número 11 del listado de pendientes).

En `CGE Tx` se consultaron estas variantes, cada una con cero resultados, sin páginas adicionales:

- `T2D CHOCALAN 66/13.2 KV 2MVA`.
- `T2D CHOCALAN 66/13.2KV 2MVA`.
- `T2D S/E CHOCALAN 66/13.2KV 2MVA`.

La búsqueda ampliada por `CHOCALAN` se completó en tres páginas de hasta 100 registros, con 202 resultados informados. No apareció un nombre que identificara un transformador de 2 MVA. Los dos registros de `CHOCALAN 66/13.2KV 5 MVA` no corresponden al equipo buscado por su diferente potencia. El equipo `T2D S/E CHOCALAN BT1`, ID `1177549966`, no permite confirmar esa identidad: se revisaron las dos páginas de sus 145 conceptos y sus campos de tensión, potencia e identificación estaban vacíos.

### Caso explorado: ALONSO DE RIBERA

El nombre de revisión `ALONSO DE RIBERA  154/66 KV` no obtuvo coincidencias directas. La búsqueda ampliada por `ALONSO DE RIBERA`, completada en tres páginas con 249 resultados informados, encontró dos candidatos de tipo Transformador 3D: `ALONSO DE RIBERA 154/66KV 75MVA 1` (ID `881587663`) y `ALONSO DE RIBERA 154/66KV 75MVA 2` (ID `881574729`). El nombre de revisión no permite elegir entre ambos.

Cada candidato tiene un trabajo `Levantamiento Infotecnica 2026 Transformador 3D`, en estado `En Revisión PMO Regulatorio`: trabajos `1140391364` y `1140391458`, respectivamente. También tienen trabajos de levantamientos anteriores; estos quedan fuera del criterio de selección acordado. Las dos búsquedas de trabajos se completaron sin páginas adicionales.

## Textos finales acordados

`{nombre}` corresponde al nombre del equipo identificado en Real-IOT. `{motivo}` corresponde a la observación del último cambio, después de excluir las líneas de fuente.

| Estado del trabajo | Texto final |
| --- | --- |
| Por Eliminar | `{nombre} (No incluido y marcado para eliminar, Motivo: {motivo})` |
| Pendiente Revisión | `{nombre} (No incluido, pendiente de validación en terreno, Motivo: {motivo})` |
| Excluidos 7T | `{nombre} (No incluido, Motivo: {motivo})` |
| Cualquier otro estado informado | `{nombre}` |
| Equipo identificado sin trabajo Infotécnica 2026 | AX vacía; detener las reglas de esa fila |

El usuario describió el tercer caso como «Excluido 7T»; la etiqueta devuelta por el catálogo consultado es `Excluidos 7T`.

Ajuste confirmado después de la primera ejecución: Penco y Tierra Amarilla muestran únicamente el nombre del equipo. La misma respuesta se aplica a cualquier estado distinto de los tres con texto detallado, sin exigir motivo ni agregarlo a AX. Un estado vacío sigue siendo un dato incompleto; no equivale a otro estado. La ausencia verificada de trabajo 2026 deja AX vacía y se registra en auditoría. No encontrar un equipo sigue siendo un caso pendiente.

Los estados pertenecen al trabajo. La respuesta comunica el motivo documentado; no modifica el estado ni supone que la eliminación ya se haya realizado.

El catálogo de `CGE Tx` consultado devolvió estos IDs relevantes:

| Estado | IDs observados |
| --- | --- |
| Por Eliminar | `1141639316`, `796015723` |
| Pendiente Revisión | `1178361647` |
| Excluidos 7T | `1138329503` |

Estos IDs son evidencia del contexto consultado, no constantes universales. La configuración futura debe permitir relacionar los IDs y etiquetas vigentes con las respuestas correspondientes. Existen estados con el mismo nombre y distintos IDs.

## Obtención y limpieza del motivo

Fuente del motivo: campo `TRAB_OBSERVACIONESULTCAMBIO` de la cabecera devuelta por `obtener_trabajo`.

Requisito confirmado: **no incluir en `Motivo` las líneas que corresponden a `Fuente`.** Debe descartarse la línea completa, incluidos nombre del documento, fila y hash que contenga. El texto restante debe conservar su significado, sin añadir explicaciones ni deducir motivos.

Como criterio de reconocimiento propuesto, tratar como línea de fuente aquella que comienza con `Fuente:`, ignorando espacios iniciales y diferencias entre mayúsculas y minúsculas. Normalizar los saltos de línea antes de evaluar cada línea. Variantes adicionales de ese formato podrán definirse durante el refinamiento.

No eliminar una frase legítima solamente porque contenga la palabra «fuente» en otra posición. La eliminación se aplica a líneas de procedencia documental.

Ejemplo de entrada validada, mostrando el contenido relevante:

```text
EQUIPO NO EXISTE
Fuente: ELIMINACIONES_CONSOLIDADO_12-11.xlsx; fila 2; SHA256 ...
```

Motivo para la salida:

```text
EQUIPO NO EXISTE
```

La procedencia puede conservarse como evidencia interna de la consulta, pero no se incorpora al texto final de AX.

## Caso validado: transformador de S/E ALAMEDA

| Dato | Valor consultado |
| --- | --- |
| Fila de revisión | `97` |
| Nombre buscado y encontrado | `T2D S/E ALAMEDA 66/15 kV 30MVA +UR` |
| Contexto | `CGE Tx`, ID `24` |
| ID de equipo Real-IOT | `1140739824` |
| Tipo de equipo | `Transformador 2D` |
| Ubicación | `Subestaciones 2022 / 6ta. Rancagua-Buin / S/E ALAMEDA / EQUIPOS NUEVOS` |
| ID y código de trabajo | `1150778437` |
| Tipo de trabajo | `Levantamiento Infotecnica 2026 Transformador 2D` |
| Estado | `Por Eliminar`, ID `1141639316` |
| Motivo registrado | `EQUIPO NO EXISTE` |
| Fuente indicada | `ELIMINACIONES_CONSOLIDADO_12-11.xlsx`, fila `2` |

La búsqueda por el nombre indicado devolvió un resultado, sin páginas adicionales. La búsqueda de trabajos del equipo también devolvió un resultado, sin páginas adicionales. Se consultó la cabecera de ese trabajo en el mismo contexto.

Salida final esperada:

```text
T2D S/E ALAMEDA 66/15 kV 30MVA +UR (No incluido y marcado para eliminar, Motivo: EQUIPO NO EXISTE)
```

Los casos de `Pendiente Revisión` y `Excluidos 7T` tienen su plantilla acordada, pero aún no se ha validado aquí un equipo y trabajo reales de ejemplo para esos dos estados.

## Encaje con la herramienta actual

Mantener separadas la conexión, la lectura de datos, la evaluación de reglas y la escritura del Excel:

- Un componente de entrada consulta Real MCP y entrega evidencia estructurada con contexto, equipo, trabajo, estado, motivo y resultado de la consulta.
- Las reglas permanecen como funciones que reciben datos y generan una observación o ceden a la siguiente, sin realizar consultas de red ni modificar la planilla.
- Las nuevas reglas de respuesta se ejecutan antes del texto de respaldo `Pendiente consulta en Real-IOT`. Actualmente ese texto termina el análisis de la fila; una regla posterior no llegaría a resolverla.
- El orden de reglas y las equivalencias entre estados y respuestas deben poder configurarse, siguiendo el enfoque basado en datos de la herramienta.

El alcance vigente, confirmado por el usuario, es **sólo Transformadores de poder: los 77 registros originales**. El análisis de 2.744 registros fue exploratorio y quedó fuera del alcance al corregirse esa indicación. Se mantiene `pendingLookupMaterials` restringido a transformadores; no se amplía la consulta por otros materiales. La conexión opcional, sus comandos de autorización y la auditoría están implementados; ver [guía de uso](uso-real-iot-mcp.md).

## Pendientes de definición

| Situación | Decisión pendiente |
| --- | --- |
| Varios equipos candidatos | Definir cómo desambiguarlos y qué respuesta dejar si no se logra una identificación inequívoca. |
| Ningún equipo encontrado por nombre o normalización de espacios | Definir las demás búsquedas alternativas y el texto final. La sustitución del prefijo por siglas se ha probado para CHOCALAN sin obtener coincidencias. |
| Varios trabajos de Infotécnica 2026 para un equipo | Definir cómo elegir el aplicable o señalar ambigüedad. No se ha acordado elegir automáticamente el más reciente ni dar prioridad a un estado. |
| Sin trabajo de Infotécnica 2026 | Resuelto: AX vacía, sin utilizar un trabajo de otro proceso como sustituto. |
| Motivo vacío o compuesto solo por líneas de fuente | Definir el texto final. No inventar un motivo. |
| Varias líneas de motivo después de la limpieza | Definir si conservar saltos de línea o unirlas para la celda de salida. |
| Estado diferente de los tres acordados | Resuelto: mostrar sólo el nombre del equipo, sin exigir motivo. |
| Datos distintos entre consultas | Definir cómo comprobar la consistencia de las lecturas y conservar su procedencia. |
| Filtro de entrada en operación de 2017 | Definir su interacción con estas respuestas. Las fechas planificadas y de cambio de estado del trabajo no son la fecha de entrada en operación del equipo. |
| Cliente C# independiente | Completar la primera autorización real mediante `mcp login`; el registro, la renovación y la compatibilidad de protocolo están probados con un servidor simulado. Validar esa primera ejecución contra el servidor con la cuenta del usuario. |

Este documento conserva el análisis y las decisiones pendientes. La integración vigente se describe en [la guía de uso](uso-real-iot-mcp.md); sólo se activa mediante `--real-iot` y no modifica la revisión de entrada.
