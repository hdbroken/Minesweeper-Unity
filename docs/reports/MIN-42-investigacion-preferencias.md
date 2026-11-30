# MIN-42 · Escritura intermitente de preferencias

## Evidencia histórica

`Logs/MIN-40/Full.xml` (30 de noviembre de 2026, 21:44:59 UTC) registró 168/169 casos. Falló `PlayerPreferencesTests.InvalidOrFutureDocumentUsesDefaultsAndCanBeExplicitlyReset("{}")`, línea 99, porque `TryReset()` devolvió false. En ese punto ya habían pasado la publicación inicial, la sustitución intencional del archivo por `{}`, la carga con defaults y la comprobación de que abrirlo no modificó sus bytes. La variante anterior (`{`) y las otras seis variantes pasaron. Los casos `LocalFactoryUsesItsOwnRootOverride` y `ResetAndWriteFailurePreserveGuestStatisticsAndPendingMatch` también pasaron en esa corrida. El XML histórico no incluye el error de E/S. A las 21:46:58 UTC, `PreferencesRecheck.xml` ejecutó los 14 casos del fixture y pasaron todos.

## Reproducción en Unity 6000.3.5f2

Se ejecutó EditMode con los 14 casos originales y tres sondas. Los originales usaron sus directorios GUID. Las sondas usaron raíces sintéticas bajo `Logs/MIN-42/`. No se cargaron escenas. La prueba de fábrica configuró y limpió su propia raíz de preferencias antes de llamar a `OpenLocal`. El override del perfil apuntó a un directorio distinto. Ambos callbacks de resultados de Unity escribieron dentro del checkout. La instrumentación solo registró fase, tipo y HRESULT. Se conservan XML y log crudos, código de sonda, parche y archivos sintéticos localmente.

| Variación | Resultado |
| --- | --- |
| Secuencia histórica con `{}` en raíces nuevas, hasta 128 iteraciones | Falló en el reset de la iteración 34 (índice desde cero). La fase fue `File.Replace`, con `IOException 0x80070497`. La sonda no inyectó bloqueos. El documento completo `{}` quedó disponible para inspección. |
| Fixture original | Falló la variante `{` en la misma aserción y con idéntica fase y HRESULT. La variante `{}` original sí pasó en esta corrida. |
| Lector abierto con `FileShare.Read` | Devolvió false con `0x80070020` durante el reemplazo, preservó `{}` y dejó limpio el stage temporal. El reset explícito tras cerrar el lector publicó los defaults. |
| Lector abierto con `FileShare.Read \| FileShare.Delete` | El reset publicó los defaults con el lector todavía abierto y no dejó un stage temporal. |
| Ruta sintética ocupada por un archivo | El caso de independencia pasó. Los dos fallos esperados fueron de preparación, `0x800700B7`, y el perfil, su checkpoint y sus estadísticas permanecieron intactos. |

Resultado de la corrida `run-1.xml`: **15/17**, cero omitidos. El inventario, SHA-256 y mtime de los archivos de producción y el digest de PlayerPrefs del juego coincidieron. Cualquier digest de claves internas del Editor se registra por separado. Los fixtures originales borran directorios propios y la sonda de repetición conserva los suyos.

## Ruta y causa

- `SceneFeedback.Awake` abre una sesión de preferencias por escena. `OpenLocal` consulta primero el override de Editor y si está vacío usa `Application.persistentDataPath`. `OnEnable` suscribe la vista previa y `OnDisable` la desuscribe y desconecta la partida. Esos callbacks no guardan. Settings solicita guardados explícitos desde Back y Reset, y el menú guarda una configuración Custom aceptada a través de `NewMatchDefaults`.
- El caso histórico llama directamente a `Open` en una raíz por caso. El lector local se dispone al salir de `Open`. El documento `{}` cae en defaults por versión ausente y la lectura no escribe. En `TryReset`, `Apply(Defaults)` mantiene los valores en memoria y `TryWrite` crea un temporal GUID de forma exclusiva, vacía el writer y sincroniza el stream. El handle de escritura se cierra antes de `File.Replace`. La captura devuelve false y el finally intenta limpiar el temporal que pertenece a esa llamada. Se demuestra un error de publicación y se descartan como requisitos para reproducirlo el catálogo, escenas, teardown y orden de la suite completa.
- La preferencia guarda un ID de tema en el documento. `PlayerPreferences` valida el ID por configuración y conserva los defaults, mientras que el selector del menú resuelve la disponibilidad mediante su catálogo. El fallo reproducido ocurre después de validar los defaults y construir el stage. No hay evidencia de que el catálogo o la opción Aurora participen en el reemplazo.
- **Mecanismo común con MIN-41, confianza alta.** Ambas pruebas sin inyección fallaron durante `File.Replace` con `0x80070497` en el mismo Windows. La comparación de lectores demuestra que un handle incompatible puede impedir publicar preferencias. **Origen concreto, indeterminado.** El código solo describe el fallo de reemplazo. Para identificar un proceso o filtro hace falta correlacionar una nueva falla con una captura local de operaciones de archivo filtrada a raíces sintéticas, si hay un trazador local autorizado. El caso histórico de MIN-40 carece de HRESULT propio.
- Los dos almacenes conservan operaciones independientes. Preferencias publica sin backup de perfil, con stage de nombre único y guardado explícito. Perfil toma el writer handle y conserva una escritura pendiente para recuperación. Las reglas de conflicto del perfil no se trasladan a preferencias ni se mezclan sus archivos.

## Entrega a estabilización

Mantener la secuencia original y convertir la comparación de permisos de compartición en regresión determinista. Debe comprobar el resultado del primer intento, los bytes anteriores y los defaults activos en memoria, y la publicación posterior al liberar el handle. Añadir diagnóstico acotado por fase y HRESULT sin datos de usuario. Si se evalúa una nueva publicación tras una colisión, usar un criterio observable y exigir revalidar la base y el stage antes de tocar el archivo confirmado. Preservar las reglas de reset explícito para documentos futuros, el guardado diferido de preferencias y todos los archivos del perfil. El dueño del bloqueo espontáneo queda abierto, con la captura filtrada como siguiente diagnóstico.
