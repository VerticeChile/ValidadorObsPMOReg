# Referencias de equipos

Requiere .NET SDK 10.0.401 (o una versión admitida por `global.json`).

```sh
dotnet run --project src/Equipos.Referencias -- revision.xlsx reference.json "$PWD"
```

Argumentos: libro de revisión, archivo JSON de referencias, directorio base y, opcionalmente, ruta de salida. Las rutas relativas se resuelven con el directorio base. Por defecto se crea `revision.referencias.xlsx` junto al archivo de entrada; el programa no sobrescribe un archivo existente ni una columna AX que ya tenga contenido.

Se procesan los registros del bloque Z:AB de `Analisis Original`. Se busca la familia del material y la coincidencia del grupo con paño, patio o nombre del activo. Para barras sin coincidencia directa se infiere el rango de tensión desde la letra del paño según el anexo de criterios, o se usa la tensión explícita del patio; se consideran candidatas las barras cuyo patio indica una tensión comprendida en ese rango. No se atribuye a un paño una barra concreta solamente por compartir tensión. Para otros materiales no se mezclan paños distintos por compartir tensión. Si no hay coincidencias verificables, AX queda vacía. Si falta la referencia o el archivo, AX informa el motivo. Una fila sin nombre se identifica como tal y se cuenta como registro de la planilla.

La salida modifica únicamente la hoja de análisis dentro de una copia del libro; las demás partes del archivo se preservan. Los resultados por tensión son candidatos para revisión y pueden aparecer en más de una fila de análisis.

## Extender las reglas

Las reglas son funciones `RuleContext -> Observation?`: devuelven una observación para terminar el análisis de la fila o `null` para que se ejecute la siguiente. Se registran en orden en el arreglo `rules` de `Program.cs`. Las reglas reciben datos ya leídos y no modifican el libro; `ReviewReader` y `ReferenceReader` se ocupan de las entradas y `ExcelOutput` de la salida.

Para ejecutar las comprobaciones del encadenamiento y el caso de barras:

```sh
dotnet run --project src/Equipos.Referencias.Pruebas
```
