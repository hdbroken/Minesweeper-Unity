# MIN-33 · Sesión de cuenta y asociación local

El flujo de invitado sigue disponible al iniciar, durante una operación o ante un fallo. El constructor de producción de `AccountSession` usa un proveedor que informa **No disponible**. La interfaz `IAccountProvider` permite verificar la base con un proveedor simulado. La composición de pantalla y el adaptador de autenticación real corresponden a sus propios alcances. Al conectar una pantalla guardada, su coordinador debe conservar una instancia, invocarla desde el hilo de Unity y usar el `GuestId` de un perfil local confirmado.

| Situación | Comportamiento |
| --- | --- |
| Primer inicio de sesión | El adaptador debe confirmar emisor, UID estable y vencimiento para obtener una sesión verificada. El vínculo requiere otra acción explícita de confirmación. |
| Reinicio y repetición | La sesión parte como invitado. Durante la restauración solo el proveedor puede obtener una sesión verificada. Un vínculo coincidente es idempotente. Una operación en curso rechaza solicitudes simultáneas y una sesión verificada omite un segundo inicio. |
| Cancelación y error | Cancelar el inicio permite seguir como invitado. El plazo de producción es de 15 segundos por operación. Si se agota, se devuelve un resultado acotado y se ignoran las respuestas de esa solicitud. Los errores del adaptador se reducen a estados sin datos personales ni diagnóstico bruto. |
| Cierre de sesión | Al aceptar la solicitud se pierde la verificación local de inmediato, incluso si falla el cierre en el proveedor. El vínculo, el perfil y la partida se conservan. El adaptador debe gestionar el cierre efectivo y los callbacks nativos. |
| Cambio de cuenta con partida pendiente | Cerrar sesión y autenticar la otra cuenta conserva la partida en el invitado, con el mismo `MatchId`, configuración y estadísticas. Si existe un vínculo anterior, la otra cuenta recibe conflicto al intentar asociarse. La operación nunca mueve progreso. |
| Expiración | Al consultar una sesión vencida se descarta la prueba en memoria y la sesión pasa a no verificada. Una verificación nueva depende del proveedor. |
| Reinstalación | Si se pierde el almacenamiento local, una instalación nueva empieza como invitado sin vínculo. Si la plataforma restaura datos locales, el vínculo solo se reconoce para el `GuestId` guardado y con verificación vigente del proveedor. |
| Eliminación de cuenta | Esta base no solicita el borrado remoto. Si el proveedor deja de verificar la cuenta, se pierde la sesión cuando se procese ese estado o caduque la verificación. Se conservan el progreso y el vínculo local para impedir una reasignación silenciosa. Cualquier retiro explícito del vínculo requiere un flujo propio. |

`account-association.bin` guarda una versión, el `GuestId` existente, una sal aleatoria de la instalación y una huella HMAC-SHA-256 del emisor y UID con campos delimitados. El archivo es un identificador seudónimo local. Su coincidencia no demuestra sesión, posesión de cuenta ni autorización y no habilita sincronización. El UID, correo, nombre, foto y credenciales quedan fuera del archivo. Un registro ilegible, de otra versión o de otro invitado impide reemplazarlo. La escritura publica un archivo completo sin reemplazar uno existente.

El proveedor debe devolver su tarea de inmediato, atender la cancelación e invalidar callbacks obsoletos antes de cambiar estado nativo. El contrato de cuenta mantiene solamente los datos mínimos de identidad verificada en memoria y usa resultados finitos para el consumidor. La separación con el archivo del perfil impide que un cambio de cuenta altere partidas, estadísticas o preferencias.

Para revertir la implementación, revertir el commit de MIN-33. El archivo de asociación queda separado de `guest.json` y `preferences.json` y el juego puede seguir leyendo ambos archivos de progreso y ajustes.
