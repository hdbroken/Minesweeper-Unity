# MIN-33 · Sesión de cuenta y asociación local

El flujo de invitado sigue disponible al iniciar, durante una operación o ante un fallo. El constructor de producción de `AccountSession` usa un proveedor que informa **No disponible**. La interfaz `IAccountProvider` permite verificar la base con un proveedor simulado.

| Situación | Comportamiento |
| --- | --- |
| Primer inicio de sesión | El adaptador debe confirmar emisor, UID estable y vencimiento para obtener una sesión verificada. El vínculo requiere otra acción explícita de confirmación. |
| Reinicio y repetición | La sesión parte como invitado. Durante la restauración solo el proveedor puede obtener una sesión verificada. Un vínculo coincidente es idempotente. Una operación en curso rechaza solicitudes simultáneas y una sesión verificada omite un segundo inicio. |
| Cancelación y error | Cancelar el inicio permite seguir como invitado. El plazo de producción es de 15 segundos por operación. Si se agota, se devuelve un resultado acotado y se ignoran las respuestas de esa solicitud. Los errores del adaptador se reducen a estados sin datos personales ni diagnóstico bruto. |
| Cierre de sesión | Al aceptar la solicitud se pierde la verificación local de inmediato, incluso si falla el cierre en el proveedor. El vínculo, el perfil y la partida se conservan. El adaptador debe gestionar el cierre efectivo y los callbacks nativos. |
| Cambio de cuenta con partida pendiente | Cerrar sesión y autenticar la otra cuenta conserva la partida en el invitado, con el mismo `MatchId`, configuración y estadísticas. Si existe un vínculo anterior, la otra cuenta recibe conflicto al intentar asociarse. La operación nunca mueve progreso. |
| Expiración | Al consultar una sesión vencida se descarta la prueba en memoria y la sesión pasa a no verificada. Una verificación nueva depende del proveedor. |
| Reinstalación | Si se pierde el almacenamiento local, una instalación nueva empieza como invitado sin vínculo. Si la plataforma restaura datos locales, el vínculo solo se reconoce para el `GuestId` guardado y con verificación vigente del proveedor. |
| Eliminación de cuenta | La operación exige confirmación explícita. Si un adaptador solicita reautenticación, solo se continúa con prueba nueva y vigente de la misma identidad. La pantalla confirma el borrado cuando el proveedor informa éxito. Se conservan el progreso y el vínculo local. Windows usa el respaldo no disponible. |

`account-association.bin` guarda una versión, el `GuestId` existente, una sal aleatoria de la instalación y una huella HMAC-SHA-256 del emisor y UID con campos delimitados. El archivo es un identificador seudónimo local. Su coincidencia no demuestra sesión, posesión de cuenta ni autorización y no habilita sincronización. El UID, correo, nombre, foto y credenciales quedan fuera del archivo. Un registro ilegible, de otra versión o de otro invitado impide reemplazarlo. La escritura publica un archivo completo sin reemplazar uno existente.

El proveedor debe devolver su tarea de inmediato, atender la cancelación e invalidar callbacks obsoletos antes de cambiar estado nativo. El contrato de cuenta mantiene solamente los datos mínimos de identidad verificada en memoria y usa resultados finitos para el consumidor. La separación con el archivo del perfil impide que un cambio de cuenta altere partidas, estadísticas o preferencias.

Para revertir la implementación, revertir el commit de MIN-33. El archivo de asociación queda separado de `guest.json` y `preferences.json` y el juego puede seguir leyendo ambos archivos de progreso y ajustes.

## MIN-34 · Pantalla Cuenta

En el menú principal, **Account** abre una página guardada en `MainScene` con controles y textos TMP. **Back** vuelve al menú y cancela una solicitud en curso. La pantalla indica sesión de invitado, verificación, espera, cancelación, falta de red y errores recuperables. El botón genérico **Sign In** permanece deshabilitado con el respaldo de Windows. Los estados de proveedor operativo y borrado se prueban con identidades sintéticas en Unity.

El borrado en el proveedor afecta la cuenta del proveedor. Desvincular quitaría la asociación seudónima local. Borrar datos del dispositivo afectaría partidas, estadísticas y preferencias. Un eventual borrado de datos remotos del juego requeriría un alcance independiente. La pantalla ofrece el borrado en el proveedor cuando el adaptador lo permite. Los otros tres flujos quedan fuera de esta entrega.

El adaptador de borrado debe confirmar la frescura y el sujeto en el momento de operar. Si solicita reautenticación, debe entregar la hora de la prueba verificada en la misma referencia temporal que usa la sesión. El contrato descarta una prueba anterior al desafío o de otra cuenta. Un cierre de página durante el borrado cancela la espera y descarta la respuesta tardía de esa visita.

La build local Windows x64 está en `Builds/MIN-34/Windows/`. Dos procesos de la build instrumentada recorrieron el menú con el respaldo de producción, cambiaron ajustes, guardaron una partida tras revelar una casilla y verificaron al reiniciar que **Continue** restauró la casilla y que Estadísticas contabilizó un único inicio. Usaron un perfil aislado bajo el nombre de producto temporal de QA y salieron con código 0. Se inspeccionaron renders de la página a 390 × 844 y 900 × 540. Los registros y capturas están en `Logs/MIN-34/ReleaseQA/`. La prueba no cambió la conectividad del equipo y ejercitó el juego sin iniciar sesión ni usar servicios de autenticación.

Ambos cierres de la build instrumentada volvieron a emitir el aviso de liberación de ComputeBuffer registrado en MIN-31. Las pruebas de dispositivos físicos y las incidencias previas de MIN-15 y MIN-27 quedan fuera de esta verificación.

Para retirar la pantalla y el contrato de borrado, revertir el commit de MIN-34.
