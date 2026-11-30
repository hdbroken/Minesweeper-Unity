# MIN-44 · Correcciones de estabilidad y ciclo de vida

## Publicación y aislamiento

MIN-41 y MIN-42 reprodujeron fallos intermitentes durante `File.Replace` con `IOException 0x80070497`. Los bloqueos dirigidos también reprodujeron `0x80070020`. El publicador permite una segunda sustitución atómica solo para esos códigos y únicamente si el candidato y la base siguen siendo los mismos. No introduce esperas, rotación manual de archivos ni un segundo intento para otros errores.

- **Perfil.** Bajo el mismo handle exclusivo del escritor, se vuelven a leer principal, backup y pendiente. Se exige que los dos commits mantengan su estado y contenido y que el pendiente aún sea válido e idéntico al stage validado. Un estado cambiado o ilegible, o una segunda excepción, conserva el bloqueo de guardado y la recuperación explícita. La ruta de creación inicial sigue usando `File.Move` y no participa del intento adicional.
- **Preferencias.** Antes de reemplazar se toman los SHA-256 del documento anterior y del temporal que posee la operación. Se exige que ambos vuelvan a coincidir antes de publicar una segunda vez, incluso si el documento anterior era inválido. La limpieza conserva su alcance al temporal propio. No se introdujo un lock de perfil ni se cambió la política previa entre escritores externos independientes. Los lectores propios habilitan renombrado mediante `FileShare.Delete` en ambos almacenes.
- **Cuenta offline.** La vista construía su sesión local con `Application.persistentDataPath` aun cuando el arranque del invitado usaba una raíz aislada. Ahora ambos consultan el mismo directorio efectivo. El fixture comprueba la ruta de la asociación del objeto creado por la escena antes de inyectar su proveedor sintético. La ruta de Windows en producción y el proveedor offline siguen siendo los mismos.
- **Fixtures.** Los tests de escena preparan raíces nuevas y distintas para perfil y preferencias antes de Play Mode. El teardown primero sale de Play Mode y, tras liberar los recursos del juego, borra ambos overrides. Los fixtures afectados conservan almacenamiento sintético de casos fallidos bajo `Logs/TestStorageFailures`. Los casos de estadísticas verifican la confirmación en cada inicio y resultado además de sus comprobaciones finales. Cuenta espera que el menú de la escena esperada esté disponible y que su botón recupere la interacción tras cancelar.

## Auditoría de ciclo de vida

| Componentes | Ruta revisada |
| --- | --- |
| `GameInitializer`, `AuthoredGameSession`, `GameController`, `MatchStatisticsRecorder` | Reiniciar desconecta el recorder anterior, cierra los bindings del HUD y tablero y detiene el temporizador. Volver al menú, deshabilitar la sesión o salir llama a shutdown. Disponer guarda el último checkpoint cuando corresponde y luego desuscribe eventos. El resultado y la identidad se aplican juntos a la snapshot. |
| `GuestProfileSession`, `PlayerPreferencesSession`, `ProfileStatisticsCoordinator` | La sesión del invitado mantiene base confirmada, progreso temporal y recuperación explícita. Preferencias usa commit o reset explícito y un documento independiente. El coordinador conserva la distinción entre disco y memoria al recuperarse de un conflicto. |
| `MatchNavigation` | Reinicia estado y sustituye su inscripción estática a `sceneLoaded` antes de cargar. Consume una configuración o snapshot una sola vez al entrar a la escena y evita cargas superpuestas. Se revisó junto con los casos de navegación y vuelta al menú. |
| `SceneFeedback`, `MatchVisualFeedback`, `CellViewPool` | El feedback se desuscribe, cancela el pulso y detiene audio al salir. El pool libera el binding al devolver una celda y sus instancias pertenecen al parent de escena. La presentación actual del tablero desactiva y desvincula sus vistas al liberar. |
| `AccountSession` | La solicitud cancela al cerrar o al llegar al límite y observa una excepción tardía del proveedor. La vista descarta resultados para visitas anteriores. Se corrigió arriba la raíz de almacenamiento usada por la instancia que crea la escena. |

El diagnóstico MIN-43 atribuyó el aviso de cierre al fallback de **2D Animation 13.0.2**. Se conserva la advertencia del paquete. No hay un recurso gráfico propio demostrado que justifique cambiar escenas, shaders, motor, pipeline o paquetes.

## Verificación

La primera corrida dirigida de Unity 6000.3.5f2 pasó 92/92. Incluyó los casos de navegación, reanudación, reinicio, finalización, invitado, preferencias y cuenta. Se usaron las rutas de resultados explícitas para el runner y su callback de rendimiento.

El control de la política sin segundo intento hizo fallar 4/5 casos dirigidos. El caso de acceso denegado siguió pasando. Con el código corregido, la última corrida dirigida pasó **80/80 y cero omitidos**, incluidos los cinco casos de política, los bloqueos persistentes sobre principal y backup del invitado, el reset de preferencias bloqueado, la recuperación posterior y Cuenta. El control y la corrida corregida están en `Logs/MIN-44/run-2.xml` y `run-3.xml`; la corrida inicial está en `run-1.xml`.

Coincidieron antes y después de las tres corridas el inventario, SHA-256 y mtime de los archivos de producción y el digest de PlayerPrefs del juego. La evidencia excluye el metadato interno mutable del Editor, registrado por separado. No se generaron builds de producción en este ticket.

Siguen abiertos el origen externo de las colisiones de Windows, la causa del fallo histórico aislado de Forest y la corrección upstream de 2D Animation. Las pruebas verifican el alcance dirigido de este ticket. La suite y el Player integrados corresponden a la validación final del lote.

Para revertir el conjunto, revertir el commit nativo de MIN-44. Los informes MIN-41 a MIN-43 y los artefactos diagnósticos conservan su evidencia independientemente del código.
