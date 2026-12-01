# MIN-48 · Historial local de partidas

`guest.json` confirma juntos el prefijo de historial, los totales oficiales y la partida pendiente. Las victorias, derrotas y abandonos explícitos después de la apertura agregan una fila con la identidad, semilla, versión de generación, coordenadas de apertura, configuración, resultado, tiempo activo y fecha UTC. Continue conserva la identidad, la apertura y el tiempo. El índice de identidades abarca todo el prefijo confirmado y complementa la ventana de 128 resoluciones de estadísticas.

Los perfiles 1 y 2 siguen siendo legibles. El primer resultado elegible publica el esquema 3 y la primera referencia a la bitácora. Los totales anteriores y las resoluciones que solo contienen estadísticas se conservan sin generar filas. Los avisos de progreso temporal existentes se aplican a los resultados pendientes de publicación. Las preferencias siguen en su almacén independiente.

## Integridad y recuperación

Cada registro de la bitácora v1 ocupa 112 bytes e incluye su ordinal y un SHA-256 encadenado. La referencia del perfil contiene versión, identidad, cantidad, longitud y digest. La reapertura verifica desde el inicio del prefijo y construye el índice. Los checkpoints comprueban un número fijo de registros mientras el tamaño, mtime e identidad del archivo coincidan. La apertura y la memoria del índice crecen con la cantidad de filas. La bitácora no tiene cuota de partidas ni rotación automática. El límite preexistente de 1 MiB de `guest.json` sigue vigente y el archivo guarda un puntero de tamaño acotado.

El respaldo valida y expone su propio prefijo. Antes de sobrescribir una cola sin confirmar se copia a un archivo `.tail-<offset>-<id>` y se vacía a disco. El offset indica dónde encajaban sus bytes. Si falla esa copia se conserva la bitácora original y se rechaza la escritura. Los temporales conservados por la recuperación y las primeras bitácoras huérfanas también quedan disponibles como evidencia. Este diseño cubre la terminación de proceso y depende del dispositivo y del sistema de archivos frente a una pérdida eléctrica. Los datos locales siguen siendo manipulables.

## Verificación

- Unity 6000.3.5f2 en Windows, con raíces de perfil y preferencias aisladas en los recorridos de escena. La suite completa pasó 180/180 casos. La corrida dirigida sobre la revisión final pasó 79/79 y confirmó las regresiones añadidas de identidad fuera de la ventana de 128 y fallo de reemplazo en New Game. Incluyó Continue, resultados, recuperación, publicación atómica y preferencias.
- .NET 8 en Windows, ejecutando los archivos C# de persistencia de producción con un adaptador mínimo para el arranque de Unity. Un proceso hijo se terminó con una cola parcial, con una fila y un temporal vaciados a disco bajo bloqueo del principal y después de la publicación. Antes de reintentar hubo 1, 1 y 2 filas confirmadas respectivamente. Después hubo 2 en los tres casos, una sola por identidad y con estadísticas y partida pendiente coherentes. Al corromper el checksum de la segunda fila, el principal se rechazó y el respaldo recuperó una sola fila, sus totales y el tablero pendiente en modo de solo lectura.
- El inventario, SHA-256 y mtime de los archivos del directorio real y el digest de PlayerPrefs del Player coinciden con el inicio. Unity sobreescribió su XML de resultados por defecto y se restauró el original desde una copia con el mismo SHA-256 y mtime. La clave de registro del Editor cambió durante las pruebas y contiene metadatos de Unity y del runner.

## Costo del checkpoint

Se midieron 15 checkpoints por fixture a intervalos de cinco segundos mediante el almacén de producción en .NET 8/Windows, con series intercaladas. Las fixtures usan un tablero Difícil de 16 × 16, 80 o 180 casillas reveladas y 128 IDs recientes. Los datos de historial son sintéticos y alternan los tres temas. La primera apertura se midió tras generar la fixture, con caché del sistema potencialmente caliente. Las mediciones de apertura y resolución son una observación por fixture. El p95 usa rango más cercano y coincide con el máximo para 15 muestras.

| Filas confirmadas | Casillas reveladas | Checkpoint p50 / p95 (ms) | Perfil (bytes) | Apertura (ms) | Resolución (ms) |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 0 | 80 | 14,226 / 19,226 | 6611 | 30,728 | 26,646 |
| 0 | 180 | 15,701 / 24,686 | 7009 | 9,659 | 17,281 |
| 1.000 | 80 | 13,269 / 21,148 | 6770 | 11,318 | 25,387 |
| 1.000 | 180 | 15,551 / 29,342 | 7168 | 13,812 | 22,456 |
| 100.000 | 80 | 13,696 / 23,397 | 6798 | 297,090 | 22,383 |
| 100.000 | 180 | 12,644 / 24,913 | 7196 | 290,921 | 28,591 |

De 1.000 a 100.000 filas, el perfil del checkpoint aumentó 28 bytes por fixture. La bitácora ocupa 11.200.000 bytes a 100.000 filas. Dentro de la dispersión observada no se vio un crecimiento sostenido de la latencia de checkpoint por cantidad de filas. La primera apertura sí subió hasta unos 297 ms, consistente con la lectura e indexación del prefijo. El ensayo completó 90 checkpoints sin rechazos.

Los logs originales, el CSV, el código del ensayo, las huellas y los errores intermedios se conservan en `Logs/MIN-48/`. El ensayo de MIN-47 queda como evidencia del diseño previo. La regresión actual no repite la build Release de MIN-45.

Para volver a una versión que solo lee los esquemas 1 y 2, conservar el perfil y su bitácora juntos y usar una copia compatible de antes de la migración. Revertir el commit de código no convierte los perfiles ya publicados en esquema 3.
