# Estado

## ZL 0.15.4

- ZL incorpora el inicio asistido de Aternos, la opción **Omitir y jugar**, el estado de servidores con reintentos y los ajustes de interfaz. Minecraft 1.21.1 admite perfiles firmados de Fabric, Forge y NeoForge. El código del publicador permite preparar la retirada de un servidor con vista previa y confirmación.
- Release compiló localmente con 0 errores y 0 advertencias. Pasaron las 334 pruebas. Los perfiles, modpacks y la entrada de Arkeology se administran por separado en `GCraft.Catalog`.

## Perfil firmado de NeoForge 21.1.268 para Minecraft 1.21.1

- El instalador oficial de NeoForge 21.1.268 coincidió con el SHA-256 publicado. La instalación offline con Java 21 generó los archivos de cliente esperados. El perfil fija sus tamaños y huellas junto con el inventario de bibliotecas.
- El perfil y la instalación base se pueden localizar a través de `artifacts/runtime-1.21.1/neoforge-21.1.268/profile-index.json`. La vista previa del publicador por línea de comandos aceptó el perfil firmado en un catálogo ficticio. Arkeology y el catálogo público conservan su configuración.
- La comprobación aislada compiló con 0 errores y 0 advertencias. El código de ZL verificó la base Java 21 y la firma, repitió la instalación desde los archivos locales y preparó los argumentos de arranque para NeoForge 21.1.268. Minecraft no se ejecutó.

## Perfiles firmados para Minecraft 1.21.1

- ZL y los publicadores admiten referencias a perfiles firmados de Minecraft 1.21.1 con Java 21. Se prepararon localmente los pares firmados para la instalación base y Fabric 0.20.1, Forge 52.1.20 y NeoForge 21.1.209. El índice está en `artifacts/runtime-1.21.1/profiles-index.json`.
- Release compiló con 0 errores y 0 advertencias. Pasaron 334 pruebas. El script de publicación conservó la selección de cada cargador en vistas previas sucesivas de un catálogo ficticio. Arkeology conserva su entrada actual y los nuevos perfiles quedan sin publicar.
- Una comprobación aislada verificó la instalación base y los inventarios de los tres cargadores con archivos locales. ZL construyó los argumentos de arranque para cada combinación. La prueba llegó hasta la preparación del proceso de Minecraft.

## Retirada de servidores desde PublicarModpack

- **Quitar servidor** prepara una vista previa firmada con el nombre, el ID y un aviso cuando se retira la última tarjeta visible. La retirada se envía solo después de pulsar **Publicar** y confirmarla.
- Release compiló con 0 errores y 0 advertencias. Pasaron las 331 pruebas, incluidas la conservación de otras entradas, la retirada del último servidor y la verificación de firmas en el catálogo e índice de iconos preparados. Las pruebas usaron un catálogo temporal y no modificaron Arkeology ni GitHub.

## Corrección de publicación de Arkeology en Windows

- **PublicarModpack** acepta los finales de línea CRLF al validar con Git el diff del catálogo. La opción se aplica solo a esa llamada y conserva los bytes del catálogo firmado.
- Se reprodujo el fallo en un repositorio temporal. La validación corregida aceptó CRLF y siguió rechazando espacios finales reales. Release compiló con 0 errores y 0 advertencias y pasaron las 328 pruebas. La publicación real en GitHub queda pendiente.

## Visibilidad de Omitir y jugar y tarjeta de usuario

- **Omitir y jugar** sigue visible con un servidor seleccionado mientras Minecraft está cerrado y ZL no está preparando el inicio. También queda disponible al cancelar la espera de Aternos.
- La tarjeta de usuario muestra el nombre y el icono de **Salir** en una fila, con más espacio horizontal y menos altura.
- Release compiló con 0 errores y 0 advertencias. Pasaron las 328 pruebas. El flujo simulado comprobó que se puede abrir el menú de Minecraft después de cancelar la espera de Aternos.

## Omitir y jugar y ajustes de la ventana de Aternos

- **Omitir y jugar** aparece a la derecha del aviso **Servidor desconectado**. Prepara el modpack seleccionado, guarda el servidor en Multijugador y abre el menú principal de Minecraft.
- La ventana de Aternos usa una cabecera oscura y controles acordes con ZL. **Abrir en el navegador** y **Cancelar** conservan sus textos. WebView2 solicita el tema oscuro al sitio. La espera conserva el lanzamiento automático tras dos respuestas consecutivas en línea.
- Release compiló con 0 errores y 0 advertencias. Pasaron las 328 pruebas, incluida la preparación del modpack y el arranque de Fabric sin argumentos de conexión directa. La apariencia del sitio integrado y el inicio real siguen pendientes de comprobación manual.

## Inicio asistido de servidores Aternos

- **Jugar** vuelve a consultar el servidor antes de preparar Minecraft. **Sin respuesta** ofrece **Reintentar** y **Desconectado** ofrece **Encender servidor** para Aternos.
- **Encender servidor** abre el panel oficial para iniciar el servidor manualmente. ZL recuerda la opción de usar el navegador predeterminado. Mientras espera, consulta cada 6 segundos durante un máximo de 10 minutos. Tras dos respuestas consecutivas en línea, vuelve a validar el catálogo e inicia el flujo de juego. Cerrar la ventana cancela la espera.
- Release compiló con 0 errores y 0 advertencias. Pasaron las 326 pruebas. Se verificaron con servicios simulados el reintento, la confirmación de encendido, la cancelación y el vencimiento. La validación manual con una cuenta de Aternos queda pendiente. El ejecutable está disponible localmente.

## Reintentos del estado de servidores

- Al abrir el panel y al pulsar **Actualizar**, ZL hace hasta tres intentos por servidor en segundo plano. Los tres puntos animados se mantienen entre intentos y se sustituyen por el estado final. **Sin respuesta** aparece cuando se agotan los tres intentos sin un resultado concluyente.
- Release compiló con 0 errores y 0 advertencias. Pasaron 320 pruebas, incluida la recuperación al tercer intento tras fallos transitorios. El cambio está disponible en el ejecutable local.

## Corrección local de la consulta de estado

- Las consultas de estado usan el protocolo de la versión indicada en el catálogo. Con el ejecutable recompilado, Arkeology respondió con 0 de 20 jugadores en 1,14 segundos. La tarjeta oculta la línea de estado cuando la consulta vence o no se obtiene una respuesta válida.
- La ventana del actualizador muestra «Descargando actualización…» y añade el porcentaje cuando está disponible.
- Release compiló con 0 errores y 0 advertencias. Pasaron 319 pruebas. La corrección está disponible en el ejecutable local.

## Fase 15 · ZL 0.15.3 publicada

- La etiqueta `v0.15.3` está sobre el mismo fondo de la ventana. La tarjeta del usuario deja espacio a la izquierda sobre la etiqueta y la imagen llega al borde inferior.
- Las tarjetas muestran el estado y, cuando Minecraft Java informa ambas cifras, los jugadores y plazas. La consulta se realiza en segundo plano al cargar y al pulsar **Actualizar**, sin agregar una consulta al flujo de **Jugar**. El catálogo conserva los datos de versión y cargador.
- Las pruebas de los ajustes cubren el protocolo de estado, los contadores opcionales y la consulta en segundo plano. Arkeology no respondió a la consulta desde esta PC. El estado «En línea» y el contador se verificaron con un servidor local simulado.
- Release compiló con 0 errores y 0 advertencias. Pasaron 317 pruebas. El commit `298301f` y la etiqueta `v0.15.3` se subieron a GitHub. [Las comprobaciones de CI](https://github.com/GusConZ/ZLauncher/actions/runs/50921072403) terminaron correctamente.
- La [Release 0.15.3](https://github.com/GusConZ/ZLauncher/releases/tag/v0.15.3) se publicó como **Latest** con los cinco adjuntos verificados. SHA-256 del instalador: `6fe599ad57401925c9d59f8d9d1a22cbf0fdb80d2bf7da0568cb63668cbae6db`. Se descargaron sin credenciales el índice, la firma y el paquete de actualización. Se verificaron la firma, el SHA-256 del paquete y la disponibilidad del instalador.
- Al publicar, esta PC tenía instalada la 0.15.2. El usuario confirmó la actualización automática a la 0.15.3.

## Fase 15 · ZL 0.15.2 publicada

- El launcher muestra su versión real en pequeño abajo a la izquierda. La comprobación de actualizaciones se ejecuta en segundo plano. Una versión superior abre la ventana oscura con esquinas redondeadas «Actualizando…» cuando el launcher queda libre y el juego está cerrado. Tras descargar y verificar el paquete, Velopack reinicia ZL.
- El panel de **Jugar** conserva su ubicación y **Cancelar**. Los mensajes usan etapas breves y porcentajes cuando existe un total. Por ejemplo, 2154 de 4366 archivos aparece como «Verificando… 49 %». El catálogo también usa «Actualizando…» mientras consulta sus datos.
- Release compiló con 0 errores y 0 advertencias. Pasaron 311 pruebas, incluidas las de progreso y detección de versiones superiores firmadas antes de descargar. Se verificaron el instalador autocontenido Windows x64, el paquete incrustado y la firma con la clave del canal de 0.15.1.
- El commit `c8d9a61` y la etiqueta `v0.15.2` se subieron a GitHub. [CI](https://github.com/GusConZ/ZLauncher/actions/runs/50912464399) compiló y ejecutó las pruebas. Se canceló [la ejecución de empaquetado](https://github.com/GusConZ/ZLauncher/actions/runs/50912493423) mientras seguía en la preparación de .NET. Se publicaron los paquetes locales ya compilados, firmados y verificados.
- La [Release 0.15.2](https://github.com/GusConZ/ZLauncher/releases/tag/v0.15.2) quedó marcada como **Latest**. El SHA-256 del instalador publicado es `f379185cba2a3eca9b6d2218079bd64e60b1db4abcbc9c1b24d47f2c56a7d873` (88 998 065 bytes). Desde el canal público se descargaron el índice firmado y el paquete completo y se confirmó su integridad. Se comprobó que esta PC tenía instalada la 0.15.1 antes de publicar y el usuario confirmó que se actualizó a la 0.15.2.

## Fase 15 · ZL 0.15.1 y canal de actualización

- La comprobación se inicia al abrir ZL y la ventana de progreso permanece abierta hasta que termina. Si el canal falla o supera el plazo, ZL avisa y abre la versión instalada.
- Se preparó el instalador autocontenido x64 de **0.15.1** con destino `GusConZ/ZLauncher` y una clave de actualizaciones independiente del catálogo. Se verificaron el paquete incrustado, el repositorio y la clave pública incorporados, y la firma y el SHA-256 del paquete. La clave privada se guardó con DPAPI en una carpeta local ignorada por Git.
- Instalador local `artifacts/phase15/update-0.15.1/installer/ZLauncher-win-x64-Setup.exe` (88 995 704 bytes). SHA-256: `efa067dd876ebdf298b673ad31cff83b5f175d8921c5723b91176b2c3a5bfb1c`. Sin firma Authenticode.
- Release compiló con 0 errores y 0 advertencias. Pasaron 307 pruebas. La instalación de 0.15.1 y el salto real a 0.15.2 quedan pendientes.
- Se configuró el entorno `release` de [GusConZ/ZLauncher](https://github.com/GusConZ/ZLauncher) para etiquetas `v*` con la clave de firma correspondiente al canal 0.15.1.
- El commit `2f2c557` y la etiqueta `v0.15.1` se subieron a GitHub. [GitHub Actions](https://github.com/GusConZ/ZLauncher/actions/runs/50905228799) compiló, ejecutó las pruebas y generó el borrador. Se verificaron la firma del índice, el SHA-256 de los cinco adjuntos y la coincidencia del paquete incrustado en el instalador. La [Release 0.15.1](https://github.com/GusConZ/ZLauncher/releases/tag/v0.15.1) se publicó como **Latest**. SHA-256 del instalador de GitHub: `8fdc1678d95f2050bac21f6f706107511d7cbca3e9affbb495d5f61a2ac85dad`.
- Se descargaron sin credenciales el índice, su firma y el paquete desde `/releases/latest/download/`. La firma y el SHA-256 del paquete público coincidieron con los esperados por el launcher.

## Fase 15 · Instalador beta local

- Se preparó ZL **0.15.0** para Windows x64 con .NET autocontenido y Velopack 1.2.161. El instalador se entrega como `artifacts/phase15/beta/ZLauncher-win-x64-Setup.exe` (88 995 702 bytes). SHA-256: `7749f088b971ba78728328d01bdd222b211b10c0d19dd081b94c55514029e11a`.
- Se comprobó que el instalador contiene exactamente el paquete generado, que ZLauncher y el runtime son x64, y que el paquete coincide con el índice firmado localmente. El instalador carece de firma Authenticode y el canal de actualización de GitHub no se configuró para esta beta.
- La solución compiló en Release con 0 errores y 0 advertencias. Pasaron las 307 pruebas. Antes de la entrega se verificó el contenido del instalador.
- El usuario confirmó la actualización de ZL 0.12.1 a 0.15.0 con el instalador local. ZL abrió con el usuario guardado. Al pulsar **Jugar** entró a Arkeology y, al repetir el arranque, reutilizó el modpack instalado.
- La Fase 15 queda abierta para la prueba de instalación limpia en otra PC o cuenta de Windows y para validar la actualización automática desde GitHub.

## PublicarModpack.exe

- Se añadió un publicador WPF para Windows x64. Usa la carpeta del ejecutable o una instancia elegida, guarda el servidor seleccionado por instancia y respeta `.zlauncherignore`. Permite agregar un servidor, preparar una vista previa y preparar `icon.png` para el índice de iconos firmado.
- El EXE reutiliza archivos sin cambios, prepara los ZIP en staging y firma con el almacén DPAPI existente. Usa Git y GitHub CLI sin invocar PowerShell. La publicación real queda pendiente de prueba. No se subieron archivos ni se cambió el catálogo público.
- La solución compiló en Release con 0 errores y 0 advertencias. Pasaron 307 pruebas, incluidas las de Fabric y Vanilla, selección por instancia, exclusiones, firma, icono y detección de cambios. El paquete de un solo archivo se entrega en `artifacts/PublicarModpack/PublicarModpack.exe`.

## Ajustes de Jugar e iconos

- Se ocultó el aviso «Actualiza el catálogo en línea antes de jugar» debajo de **Jugar**. El botón sigue verificando el catálogo y el resto de los avisos y el progreso conservan su ubicación.
- Los iconos de servidores son cuadrados con esquinas redondeadas. Se restauró el diseño original del botón **Salir** del perfil.
- Release compiló en la ruta original con 0 errores y 0 advertencias. Pasaron las 304 pruebas.

## Iconos remotos de servidores

- **Actualizar** consulta el índice firmado de iconos y muestra cada imagen disponible junto al nombre del servidor. Una imagen ausente o inválida deja la tarjeta disponible. **Jugar** conserva su flujo de verificación y lanzamiento.
- El JPG de Arkeology y su índice firmado se publicaron en `GusConZ/GCraft.Catalog` en el commit `5c22ca2`. Se verificaron por HTTPS la firma, el tamaño de 90 269 bytes y el SHA-256 tanto desde el commit como desde `main`. El catálogo principal conserva su formato.
- Release compiló en la ruta original con 0 errores y 0 advertencias. Pasaron las 304 pruebas, incluidas las comprobaciones de integridad, carga de imagen, reutilización en memoria y disponibilidad de la tarjeta si falla el icono.

## Estado de descarga en la interfaz

- Se restauró la ubicación original de los controles y los mensajes. El catálogo muestra su estado debajo de la lista de servidores. El panel de preparación del juego conserva la barra de progreso y el botón **Cancelar**, e indica si ZL verifica los archivos, descarga Minecraft y Java, descarga el modpack o aplica sus cambios. El panel se oculta al abrir el juego.
- Con la posición original restaurada, Release compiló en la ruta original con 0 errores y 0 advertencias y pasaron las 301 pruebas. La prueba de progreso comprueba que el mensaje de la descarga inicial se muestra en el panel de preparación.

## Perfil local y modpacks de Releases para varios servidores

- **Jugar** permite una sesión local en servidores autorizados mediante `allowLocalProfiles` en el catálogo firmado y verificado en línea. Arkeology conserva su configuración anterior. Un valor explícito `false` revoca la autorización. ZL mantiene una instancia por servidor y versión de Minecraft, y añade el destino elegido al `servers.dat` de esa instancia.
- El publicador acepta `-ServerId` y `-AllowLocalProfiles`. Los archivos de Releases incluyen el ID del servidor en su etiqueta y ZL rechaza una URL que pertenezca al modpack de otro servidor. La vista previa firmada del servidor ficticio `otra-zona` preparó una Release propia y conservó la entrada de Arkeology. La vista previa de PruebaArk devolvió «Sin cambios».
- Release compiló en la ruta original con **0 errores y 0 advertencias**. Pasaron **300 pruebas**, incluidas las de autorización, revocación, instancias separadas y verificación del catálogo. No se publicó un servidor nuevo ni se abrió Minecraft para esta comprobación.

## Perfiles firmados para Minecraft 1.21.11 y 26.2

- ZL admite referencias desde el catálogo firmado a un inventario de instalación y, cuando corresponde, a un perfil de cargador firmado. Comprueba SHA-256, firma del editor, versión, Java, orígenes de archivos y argumentos de lanzamiento antes de usar el perfil. Arkeology conserva el flujo integrado de Minecraft 1.21.1 con Fabric.
- Se prepararon ocho perfiles en `artifacts/remote-runtime-profiles/profiles/`. Minecraft 1.21.11 usa Java 21 y ofrece Vanilla, Fabric 0.20.1, Forge 61.2.1 y NeoForge 21.11.48. Minecraft 26.2 usa Java 25 y ofrece Vanilla, Fabric 0.20.1, Forge 65.1.0 y NeoForge 26.2.0.95. El índice local contiene las URL de los perfiles iniciales.
- Los cuatro instaladores oficiales de Forge y NeoForge terminaron offline en `artifacts/`. Se fijaron sus salidas verificadas en los inventarios. Una segunda comprobación, a través del instalador y el preparador de ZL, verificó 5074 archivos de 1.21.11, 5562 archivos de 26.2 y construyó los ocho procesos de arranque con sus perfiles firmados, sin abrir Minecraft. El publicador aceptó una vista previa con Minecraft 26.2 y NeoForge que incluía las referencias firmadas.
- Release compiló con **0 errores y 0 advertencias** en `src/GCraft.App/bin/Release/net10.0-windows/ZLauncher.exe`. Pasaron **297 pruebas**. No se publicó ningún perfil ni catálogo en GitHub.

## Selección de Minecraft y cargador desde el catálogo

- El catálogo elige el perfil de ejecución. ZL admite Vanilla para Minecraft 1.21 y 1.21.1, y Minecraft 1.21.1 con Fabric 0.20.1, Forge 52.1.20 o NeoForge 21.1.209. Los perfiles disponen de inventarios fijados. Si el servidor cambia de versión de Minecraft, ZL conserva su instancia anterior y activa una de la versión nueva.
- El publicador conserva el perfil vigente por defecto. Permite indicar las versiones explícitamente o importar los componentes de `mmc-pack.json` con `-ReadRuntime`. La preparación local comprobó los cuatro tipos de perfil. PruebaArk, con la copia del catálogo publicado en `b6430e8`, devolvió «Sin cambios respecto al catálogo firmado».
- Release compiló con **0 errores y 0 advertencias** en `src/GCraft.App/bin/Release/net10.0-windows/ZLauncher.exe`. Pasaron **295 pruebas**. Una integración local instaló 4366 archivos de Vanilla 1.21 desde objetos oficiales, verificó el manifiesto y construyó el proceso de conexión directa sin iniciarlo. Se verificó el SHA-256 oficial del instalador de NeoForge. El preparador de ZL ejecutó la instalación offline en una ubicación de prueba, verificó las bibliotecas resultantes y construyó el proceso de arranque. No se abrió Minecraft ni se publicaron cambios.

## Arkeology · ZIP de distribución para modpacks

- El publicador recorre `minecraft` con las reglas de `.zlauncherignore`. Mantiene los JAR de `mods` y los ZIP de recursos y shaders como descargas individuales. Agrupa los demás archivos admitidos por carpeta, incluida la raíz. El catálogo fija las rutas de descarga, tamaños y SHA-256 de los ZIP, y se firma con la clave existente.
- ZL comprueba los ZIP y los extrae en staging. Conserva las rutas relativas, admite extras de raíz como `TrashSlotSaveState.json` y rechaza rutas que salgan de la instancia, enlaces, archivos ejecutables y colisiones. Se mantienen los respaldos y las preferencias locales editadas, salvo `options.txt` cuando el editor publica una versión distinta de ese archivo. El contenido extraído tiene un límite separado de las descargas del catálogo.
- La prueba local del script preparó 302 archivos en tres ZIP y un JAR individual. Una repetición sin cambios no preparó otra publicación. Al modificar un archivo de configuración, solo preparó un ZIP nuevo. La vista previa de PruebaArk usó una copia del catálogo publicado por el usuario en `817bffb` y preparó dos ZIP. Reutilizó los enlaces de los cuatro mods, el paquete de recursos y el shader.
- Release compiló con 0 errores y 0 advertencias en `src/GCraft.App/bin/Release/net10.0-windows/ZLauncher.exe`. Pasaron **291 pruebas**. Entre ellas hay pruebas del catálogo firmado actual y anterior, instalación y actualización de más de 256 archivos, conservación de archivos editados y rechazo de rutas inseguras. Se conservan las versiones de Minecraft y los cargadores admitidos.
- Las verificaciones de publicación se hicieron en modo de preparación local. Esta entrega no creó Releases ni actualizó GitHub.

## Arkeology · Distribución desde GitHub Releases

- El script recorre el directorio `minecraft` completo con reglas de `.zlauncherignore` y detiene la preparación si quedan archivos que ZL no instala. El manifiesto puede incluir `options.txt` en la raíz y conserva los espacios en nombres de archivos de Releases. La preparación sin publicación de PruebaArk produjo 13 entradas: 4 mods, 6 configuraciones, un paquete de recursos, un shader y `options.txt`. Release compiló en la ruta original con 0 errores y 0 advertencias y pasaron 281 pruebas.
- El inventario de Releases admite configuraciones anidadas y JSON5. La preparación local desde Fabulously Optimized en ElyPrism verificó las 62 rutas de `config`, incluidas 57 en subcarpetas y tres JSON5. El catálogo enlaza 40 archivos de contenido distinto. Release volvió a compilar con 0 errores y 0 advertencias y pasaron 279 pruebas. La preparación no publicó archivos.
- ZL admite un inventario firmado de Arkeology con todos sus archivos en Releases de `GusConZ/GCraft.Catalog`. Los enlaces identifican una etiqueta fija y el repositorio y la categoría del archivo. La descarga mantiene los límites de tamaño, la comprobación SHA-256, la reanudación y la lista de redirecciones de GitHub permitidas.
- `tools/Publish-Arkeology.ps1` prepara el inventario a partir de la selección completa de archivos de una instancia local. Firma con la clave existente, reutiliza los enlaces de archivos intactos y prepara binarios solo para los archivos nuevos o modificados. La publicación se ejecuta únicamente con `-Publish`. El comando y las extensiones admitidas figuran en el [README](../README.md#publicar-arkeology-desde-una-instancia-de-pruebas).
- El inventario de Releases sincroniza los TXT de shaders. Al retirar extras del catálogo, el launcher mueve al respaldo los archivos que instaló y siguen intactos. Mantiene los archivos personales y los ajustes editados.
- Release compiló en `src/GCraft.App/bin/Release/net10.0-windows/ZLauncher.exe` con 0 errores y 0 advertencias. Pasaron 277 pruebas, incluidas las de redirección, reanudación, actualización y retirada. La preparación local verificó la migración desde el catálogo anterior, la firma, una repetición sin cambios, una modificación con un solo archivo y una retirada sin binarios nuevos.
- El usuario publicó PruebaArk con el formato de archivos individuales en el commit `817bffb` de `GCraft.Catalog`. La Fase 15 sigue pendiente.

## 2026-12-17 · Fase 14 · Seguridad y optimización

Los ajustes de paquetes de recursos quedaron en el commit local `ec75176`. La Fase 14 está en `codex/fase-14` y queda pendiente de aprobación.

- Velopack rechaza índices firmados con campos duplicados, incluso si solo varían las mayúsculas. Cada paquete completo debe llevar el nombre que corresponde a su versión firmada y al canal `win-x64`. La lista de paquetes se habilita tras validar el índice completo. Se mantienen la verificación SHA-256 y la comprobación del paquete preparado antes de aplicarlo.
- ZL solicita el catálogo y su firma en paralelo con el mismo plazo de descarga. La verificación sigue precediendo al uso o almacenamiento del catálogo. Una prueba de regresión mantiene pendiente la respuesta del catálogo hasta que llega la petición de firma y comprueba que la carga finaliza. Se verificaron también la cancelación, el uso de caché ante un fallo de transporte y el rechazo de una firma alterada. La mejora se comprobó como concurrencia de peticiones, sin medir tiempos contra GitHub.
- Se documentó el procedimiento de rotación independiente de claves del catálogo y del actualizador en [SECURITY.md](SECURITY.md). La verificación de esta fase se hizo con pruebas automatizadas. Sigue pendiente probar una transición real cuando se programe una rotación.
- Release generó `src/GCraft.App/bin/Release/net10.0-windows/ZLauncher.exe` con **0 errores y 0 advertencias**. La suite Release pasó **271 pruebas**, con 0 fallos y 0 omisiones. La revisión de dependencias directas y transitivas con `dotnet list GCraft.Launcher.slnx package --vulnerable --include-transitive --no-restore` no devolvió avisos en los orígenes configurados para ninguno de los ocho proyectos.
- Los cambios de esta fase quedaron locales. La Fase 15 permanece pendiente.

## Paquetes de recursos de Arkeology desde GitHub

Con autorización del usuario, se publicaron las carpetas de Arkeology, el ZIP de prueba y el catálogo firmado en [GCraft.Catalog, commit 99a637f](https://github.com/GusConZ/GCraft.Catalog/commit/99a637fb48b722344c95fb4f66d4f86c723ee26a). La prueba WPF pulsó **Jugar** con el catálogo público de `main` y una instancia nueva de Fabric en `artifacts/`. El sincronizador real descargó `arkeology-prueba.zip` en `game/gcraft/fabric/resourcepacks/`. Se confirmaron 205 bytes y SHA-256 `49c12134bb36298fc1964797569e460bf596f4e5fd9c13945d8d4d5db0dd0704`. La prueba sustituyó la instalación base y el arranque de Minecraft, y conservó la consulta y descarga reales.

ZL acepta ZIP declarados en `pack.resourcePacks` desde `modpacks/<id-del-servidor>/resourcepacks/` del catálogo de confianza. El ID de la ruta debe coincidir con el del servidor y se mantienen las comprobaciones de tamaño y SHA-256.

En `artifacts/arkeology-resourcepack-test/GCraft.Catalog/` se preparó la estructura inicial con `configs/`, `resourcepacks/` y `shaderpacks/`. El ZIP de prueba contiene solo metadatos. Se verificó el catálogo publicado con la clave pública que usa ZL.

Release compiló en la ruta original con 0 errores y 0 advertencias. Pasaron las 266 pruebas. La publicación se limitó al catálogo y la Fase 14 sigue pendiente.

## 2026-12-17 · Fase 13 · GitHub Actions y Releases

La Fase 12 aprobada quedó en el commit local `e80718c`. La Fase 13 está en `codex/fase-13`, pendiente de aprobación. La Fase 14 sigue pendiente.

- `ci.yml` compila y prueba Release en Windows con .NET SDK 10.0.403. `release.yml` se inicia manualmente desde una etiqueta estable en la rama predeterminada y separa el empaquetado y la firma del trabajo que crea un borrador. Los permisos de escritura se limitan a ese último trabajo.
- El empaquetado fija el repositorio de GitHub y la clave pública del editor. ZL puede obtener las actualizaciones desde la última release publicada por HTTPS, con redirecciones limitadas a GitHub. Se verifican la firma del índice y el SHA-256 del paquete. La fuente local sigue disponible para paquetes de prueba.
- Release compiló en `src/GCraft.App/bin/Release/net10.0-windows/ZLauncher.exe` con **0 errores y 0 advertencias**. Pasaron las **265 pruebas**, incluidas las descargas y redirecciones simuladas. `actionlint` 1.7.9 validó ambos workflows. El analizador de PowerShell validó los scripts de empaquetado y firma.
- Se generó y se comprobó localmente un instalador, un portátil y un paquete `0.13.0` con índice firmado en `artifacts/phase13/package/releases/`. Se usaron una clave efímera y un repositorio ficticio. El instalador de prueba carece de firma Authenticode. El repositorio de trabajo no tiene remoto configurado. No se ejecutaron acciones alojadas ni se creó o publicó una release real. La configuración de producción figura en [.github/workflows/README.md](../.github/workflows/README.md).
- Una instalación en una computadora nueva guarda los datos en `%LOCALAPPDATA%\.zlauncher` y pide un nombre de usuario si no encuentra un perfil local válido.

## 2026-12-17 · Fase 12 aprobada

El usuario aprobó la integración de Velopack después de la prueba local de actualización de 0.12.0 a 0.12.1.

## 2026-12-17 · Fase 12 · Velopack

La Fase 11 aprobada quedó en el commit local `9157641`. La Fase 12 está en `codex/fase-12`, pendiente de aprobación. La Fase 13 sigue pendiente.

- Se integraron Velopack y `vpk` **1.2.161** con .NET 10. El ejecutable de desarrollo se compiló en `src/GCraft.App/bin/Release/net10.0-windows/ZLauncher.exe`. Release terminó con **0 errores, 0 advertencias y 261 pruebas correctas**.
- En el canal de prueba `win-x64` se generaron versiones autocontenidas `0.12.0` y `0.12.1` bajo `artifacts/velopack/`. La fuente es una carpeta local configurada con `ZL_UPDATE_FEED`. Se verifican la firma ECDSA P-256 del índice y el SHA-256 del paquete completo al preparar la copia y antes de aplicar. Las pruebas cubren firma alterada, ruta inválida y paquete manipulado.
- Se verificó la ubicación real de una copia portátil de `0.12.0`, la preparación del paquete firmado y la solicitud de reinicio. El aplicador nativo de Velopack sustituyó la copia portátil por `0.12.1` sin reiniciarla. Un archivo de datos externo a la copia conservó su hash. La evidencia está en `artifacts/velopack/smoke/native-update.log`.
- El instalador x64 en `artifacts/velopack/releases/ZLauncher-win-x64-Setup.exe` es un artefacto de prueba sin firma Authenticode. La clave privada de validación fue efímera. No se instaló ZL en el perfil de Windows, no se tocó la carpeta de datos real y no se publicó nada.

## 2026-12-17 · Fase 11 aprobada

El usuario aprobó la interfaz de ZL y los ajustes de perfiles, instancias y preparación del modpack. La última verificación de la fase registró 257 pruebas correctas.

## 2026-12-17 · Datos en .zlauncher e instancias por modpack

ZL usa `%LOCALAPPDATA%\.zlauncher`. En el primer inicio, si el directorio nuevo no existe, renombra `%LOCALAPPDATA%\GCraft` en el mismo directorio padre para conservar el perfil, las instancias y el runtime local. Si ya existen ambas carpetas, usa `.zlauncher` y conserva la anterior íntegra. Los artefactos de prueba del repositorio permanecen en su ubicación.

Cada modpack se vincula de forma persistente al ID de su servidor. **Jugar** activa únicamente la instancia de ese ID. Se adopta una instancia compatible anterior llamada **Arkeology** si estaba sin asociar. Las demás instancias anteriores se conservan. La base y los cargadores pueden compartirse, mientras que `mods`, `config`, `saves` y `servers.dat` quedan en el directorio de juego de cada instancia.

Release compiló en la ruta original con 0 errores y 0 advertencias. Pasaron las 257 pruebas, incluidas la migración en carpetas temporales, la conservación de un archivo de mundo y la separación de dos modpacks con el mismo nombre. La migración real se realizará al abrir la aplicación. No se publicó nada en GitHub.

## 2026-12-17 · Arkeology en la lista de Multijugador

Al pulsar **Jugar**, ZL guarda Arkeology en el `servers.dat` del directorio de juego del cargador activo. Usa la dirección del catálogo firmado, conserva las entradas previas y reutiliza o hace visible una entrada con la misma dirección. Si falta el archivo principal, puede recuperar la lista anterior. Si no puede leer la lista, conserva el archivo. La escritura se prepara en un temporal antes de aplicar el cambio.

La instalación seguirá usando `%LOCALAPPDATA%\GCraft`. Las instancias se guardan bajo `Instances/<id>/game/`. Release compiló en la ruta habitual con 0 errores y 0 advertencias. Pasaron las 254 pruebas, incluidas cinco comprobaciones con archivos temporales para creación, deduplicación, conservación de datos, entradas ocultas y recuperación. No se inició Minecraft ni se publicó nada en GitHub.

## 2026-12-17 · Configuraciones por modpack y actualización al jugar

- El catálogo firmado admite configuraciones en `modpacks/<id-del-servidor>/configs/`. El ID de la ruta debe coincidir con la entrada. Se mantiene la ruta anterior `configs/` para catálogos existentes. El destino local sigue siendo `config/` y se preservan los ajustes personales.
- **Actualizar** conserva su función. **Jugar** actualiza y verifica el catálogo antes de sincronizar y lanzar el servidor seleccionado. Si la verificación falla, solo se obtiene la caché o el servidor desapareció, se detiene el inicio. La cancelación incluye la consulta del catálogo.
- Release compiló en la ruta habitual con 0 errores y 0 advertencias. Pasaron las 249 pruebas. Las pruebas locales cubren un ID distinto de Arkeology, el rechazo de rutas de otro servidor, la sincronización de configuraciones, la actualización del paquete antes de jugar y el caso en que desaparece el destino. No se publicó nada en GitHub ni se ejecutó Minecraft.

## 2026-12-17 · Fase 11 · Estado del juego

Se quitaron las letras ZL del formulario, el panel principal y la barra. Se conserva el icono. **Jugar** se atenúa y pasa a **En ejecución** durante la preparación. El panel de progreso y la cancelación siguen disponibles. Cuando se obtiene el proceso de Minecraft, el botón pasa a **Detener** en rojo y desaparece el mensaje de inicio. **Detener** solicita el cierre normal de la ventana. Al terminar el proceso, se recupera **Jugar**.

La conexión directa pasa la dirección mediante Quick Play. La lista de servidores de Minecraft se mantiene separada. Para poder reintentar desde el juego, se puede agregar `Arkeology.aternos.me:34929` una sola vez en **Multijugador** en la instancia usada por ZL.

Release se compiló en la carpeta habitual tras cerrar la instancia que bloqueaba sus bibliotecas. El resultado final fue de 0 errores, 0 advertencias y 246 pruebas correctas. Se verificaron [En ejecución](../artifacts/phase11-preview/zl-en-ejecucion.png) y [Detener](../artifacts/phase11-preview/zl-detener.png) en WPF con un proceso simulado.

## 2026-12-17 · Fase 11 · Ajuste final de la interfaz

- El panel oculta los dos servidores ficticios de `example.org`. Arkeology queda visible y seleccionable en el catálogo actual. El filtro es local al launcher y la publicación firmada se conserva.
- La interfaz utiliza gris oscuro fijo. El fondo, el logotipo ZL, el botón **Jugar** y el borde de la tarjeta seleccionada conservan sus variantes de día y noche.
- La barra de ventana incluye el icono y los controles de minimizar, maximizar, restaurar y cerrar. El icono se preparó a partir de la imagen aportada, centrado en el cuadrado redondeado y reflejado horizontalmente, y se incrustó en `ZLauncher.exe`.
- Release compiló en la carpeta habitual con 0 errores y 0 advertencias. Pasaron las 245 pruebas y Windows extrajo el icono del ejecutable. La ventana WPF se verificó con catálogo simulado. Capturas de [día](../artifacts/phase11-preview/zl-final-dia.png) y [noche](../artifacts/phase11-preview/zl-final-noche.png).

## 2026-12-16 · Fase 11 · Interfaz personalizada

La Fase 10 quedó registrada en el commit local `9ccbc96`. El trabajo de la Fase 11 está en la rama `codex/fase-11`, pendiente de aprobación.

- Se renovaron la pantalla de perfil local y el panel de servidores con la marca GCraft, un paisaje geométrico de atardecer y una paleta oscura. La captura aportada sirvió de referencia para la ambientación y la jerarquía de las acciones.
- **Jugar** es la acción principal del catálogo. Los controles de perfil, instalación e instancias mantienen sus comandos. La interfaz conserva el progreso, los avisos y la cancelación.
- Se cotejaron los 13 enlaces a comandos y los 9 elementos con nombre frente al commit anterior. Se abrió la ventana WPF compilada fuera de pantalla con un perfil temporal y un catálogo simulado. Se confirmó que **Continuar** habilita el panel, que **Jugar** queda disponible para la entrada de demostración y que **Cambiar perfil** vuelve al formulario.
- Las capturas actualizadas de 984 × 603 px se guardaron en [perfil.png](../artifacts/phase11-preview/perfil.png) y [servidores.png](../artifacts/phase11-preview/servidores.png). Los archivos son locales y están excluidos de Git. La comprobación visual no contactó con Arkeology ni inició Minecraft.

### Compilación y pruebas de la Fase 11

| Configuración | Errores | Advertencias | Pruebas correctas | Fallidas | Omitidas |
| --- | ---: | ---: | ---: | ---: | ---: |
| Debug | 0 | 0 | 242/242 | 0 | 0 |
| Release | 0 | 0 | 242/242 | 0 | 0 |

El primer intento de Release en el destino habitual falló porque una instancia abierta de GCraft bloqueaba tres bibliotecas. La compilación y las pruebas finales de Release se ejecutaron con `--artifacts-path artifacts/phase11-release` para dejar abierta esa instancia. La Fase 11 queda pendiente de aprobación y las fases posteriores siguen pendientes.

### Ajuste de altura en el ejecutable habitual

La ventana abre centrada y sin maximizar. Su altura inicial máxima bajó de 820 a 680 unidades de WPF y se reduce cuando el área de trabajo es baja. Se redujo la altura del paisaje del catálogo para dejar más espacio a los controles.

Se recompiló Release en `src/GCraft.App/bin/Release/net10.0-windows/` con 0 errores y 0 advertencias. Pasaron las 242 pruebas y se volvieron a capturar ambas pantallas desde la compilación de Release.

### Inicio con el perfil guardado

GCraft abre directamente el panel cuando recupera un perfil offline válido. En la primera apertura o si falta un perfil válido, muestra el formulario. **Cambiar perfil** sigue disponible y permite guardar otro nombre para el próximo inicio.

Release se recompiló en la ruta habitual, con 0 errores, 0 advertencias y 243 pruebas correctas. Se verificó la reapertura con un perfil guardado en disco, la selección del catálogo simulado y el cambio manual de perfil.

### Nombre del ejecutable

El proyecto WPF genera `ZLauncher.exe` en `src/GCraft.App/bin/Release/net10.0-windows/`. La interfaz conserva la marca GCraft. Release compiló con 0 errores y 0 advertencias, y pasaron las 243 pruebas.

### Marca ZL y panel simplificado

El título y la marca visible pasan a ser **ZL**. El paisaje queda libre en el centro. A la derecha, las tarjetas muestran nombre, versión de Minecraft y cargador cuando está declarado en el catálogo. A la izquierda, **Salir** vuelve al formulario de nombre y **Opciones** guarda los controles de instalación e instancias. Se mantiene la ruta de datos `%LOCALAPPDATA%\GCraft`.

**Jugar** ejecuta la preparación asíncrona existente y pasa el destino a Minecraft. Durante la operación aparece un panel compacto con estado y cancelación. Los avisos del catálogo se muestran cuando se carga, queda vacío, usa caché o falla.

Release compiló en la ruta habitual de `ZLauncher.exe` con 0 errores y 0 advertencias. Pasaron las 243 pruebas. Se verificaron la apertura del panel, la preparación cancelable y el regreso al formulario en la ventana WPF con servicios simulados. Capturas de [perfil](../artifacts/phase11-preview/zl-perfil.png), [servidores](../artifacts/phase11-preview/zl-servidores.png) y [preparación](../artifacts/phase11-preview/zl-preparando.png).

### Preparación automática y fondos por hora local

Se quitó **Opciones** y el formulario muestra **Usuario** sin la ayuda fija. **Jugar** conserva la instancia activa o selecciona una existente. Si hace falta, crea la instancia para Arkeology. Verifica la instalación y reutiliza los archivos válidos de Minecraft, Java y el cargador. La primera instalación y la sincronización siguen siendo cancelables. Una copia fuera del repositorio usa el almacenamiento local de ZL descrito en [DECISIONS.md](DECISIONS.md).

Los fondos aportados se incluyen con un tema claro de 06:00 a 17:59 y uno oscuro el resto del día. Se verificó el cambio de recursos en la ventana WPF a las 05:00, 06:00, 17:00 y 18:00. Capturas de [Usuario](../artifacts/phase11-preview/usuario-dia.png), [día](../artifacts/phase11-preview/servidores-dia.png) y [noche](../artifacts/phase11-preview/servidores-noche.png).

La compilación Release de `ZLauncher.exe` en la ruta habitual terminó con 0 errores y 0 advertencias. Pasaron las 244 pruebas. La comprobación visual usó un catálogo y una instalación simulados. Incluyó la cancelación desde el panel de preparación, sin iniciar Minecraft ni conectar con Arkeology.

## 2026-12-16 · Fase 10 aprobada

La Fase 07.4 quedó en el commit local `93e8a19`. La Fase 10 fue aprobada y se registra localmente en `codex/fase-10`. Reutiliza el soporte de cargadores, el catálogo firmado y la sincronización de mods de la fase anterior.

- El cargador y el paquete descargan hasta cuatro archivos simultáneamente, reutilizan contenido verificado y reanudan parciales al volver a pulsar **Jugar**. Se muestra velocidad media y tiempo restante estimado durante la descarga. Se comprueban tamaño y SHA-256 antes de aplicar archivos.
- Se reparan bibliotecas del cargador, mods y ZIP gestionados. Se admiten configuraciones, paquetes de recursos y shaders opcionales. Se preservan las configuraciones personalizadas y los archivos adicionales ajenos a GCraft. Las reglas de actualización y recuperación figuran en [DECISIONS.md](DECISIONS.md).
- No se añadieron dependencias ni se cambió el instalador base de Java y Minecraft. No se publicó el catálogo ni se modificaron Aternos o la carpeta del launcher oficial.

### Verificación local

Se ejecutaron `dotnet build GCraft.Launcher.slnx -c <configuración> --no-restore -m:1` y `dotnet test --solution GCraft.Launcher.slnx -c <configuración> --no-build --no-restore` con .NET 10.

| Configuración | Errores de compilación | Advertencias | Pruebas correctas | Fallidas | Omitidas |
| --- | ---: | ---: | ---: | ---: | ---: |
| Debug | 0 | 0 | 242/242 | 0 | 0 |
| Release | 0 | 0 | 242/242 | 0 | 0 |

Los 18 casos añadidos cubren el catálogo firmado con campos opcionales, orígenes y nombres, HTTP 200/206/416, rangos inválidos, cancelación, reanudación con datos parciales corruptos, concurrencia, progreso, reparación de ZIP, protección de ajustes y reversión ante un fallo al aplicar. Se usaron respuestas simuladas y directorios temporales. No se repitió la conexión en juego ni se ejecutó Forge. El catálogo público de Arkeology conserva Fabric API y aún no declara los extras opcionales. La reanudación con servidores externos y los nuevos extras en juego quedan sin validación en vivo.

## 2026-12-16 · Fase 07.4 aprobada

El administrador confirmó la sincronización del paquete y la entrada al servidor Arkeology con Fabric desde GCraft. Queda validado ese flujo de extremo a extremo. Forge se comprobó hasta preparar el proceso y sigue sin prueba en juego.

## 2026-12-16 · Fase 07.3 ampliada, registro de implementación

**07.2 aprobada.** El administrador confirmó que pudo entrar a Arkeology desde GCraft con el perfil local de la 07.2. En la 07.3 se adelantó el trabajo de cargadores y sincronización solicitado para Minecraft Java 1.21.1. La entrada al mundo con el nuevo paquete queda pendiente de la 07.4.

### Publicación y funcionamiento

- Se publicó [bbe046b en GusConZ/GCraft.Catalog](https://github.com/GusConZ/GCraft.Catalog/commit/bbe046b93d4b93785998b4a8903c29ff2bd08779) en `main`. Solo se enviaron `README.md`, `catalog.json` y `catalog.json.sig`. Se conservan los dos ejemplos y se añade Arkeology como primera opción, con `Arkeology.aternos.me:34929`. El lector de GCraft descargó y validó la nueva firma desde la URL pública.
- La dirección, el puerto, el cargador y los mods proceden del catálogo firmado de esquema 2. Se conserva la consulta de esquema 1. La nueva clave de confianza sustituye la clave efímera de pruebas. El material de firma cifrado en `artifacts/catalog-signing/` debe conservarse para futuras publicaciones y no se distribuye con el launcher.
- **Jugar** prepara automáticamente la base Vanilla, Java 21, el cargador de la entrada seleccionada y el paquete del cliente. Arkeology usa **Fabric 0.20.1** y [Fabric API 0.116.19+1.21.1](https://modrinth.com/mod/fabric-api/version/xAFIszFy). Se comprobó el SHA-512 publicado por Modrinth y se fijó el SHA-256 del JAR de 2.453.994 bytes en el catálogo.
- **Forge 52.1.20** se probó en una instalación independiente con un paquete vacío. Se ejecutó su instalador oficial verificado con el Java aislado autorizado y se comprobó el resultado del instalador sin conexión integrado en GCraft. Forge no se mezcla con Fabric ni se ofrece como segundo cargador simultáneo de Arkeology.
- Las descargas se limitan a los orígenes permitidos. Las bibliotecas y los mods se verifican por tamaño y SHA-256. La sincronización reutiliza los mods válidos, reemplaza el conjunto mediante una carpeta temporal y guarda el anterior. Se separan ajustes, mods y mundos por instancia y cargador. El alcance actual cubre JAR de cliente con enlace directo de Modrinth. Las dependencias de cada mod deben figurar explícitamente en el manifiesto.

### Verificación final

| Configuración | Errores | Advertencias | Correctas | Fallidas | Omitidas |
| --- | ---: | ---: | ---: | ---: | ---: |
| Debug | 0 | 0 | 224 de 224 | 0 | 0 |
| Release | 0 | 0 | 224 de 224 | 0 | 0 |

Se ejecutaron `dotnet build GCraft.Launcher.slnx` y `dotnet test --solution GCraft.Launcher.slnx` en ambas configuraciones. Los 17 casos adicionales cubren el esquema del catálogo, firma y caché, cambio de destino, argumentos de ambos cargadores, rutas, integridad, cancelación, recuperación y descargas incrementales. No se añadieron paquetes NuGet.

La prueba WPF automatizada utilizó un perfil temporal, los 4.366 archivos de la base verificada y el catálogo público. Se preparó la solicitud de Arkeology con su mod real. Para la comprobación aparte de Forge se sustituyó el paquete en memoria sin cambiar la publicación. Se comprobó la existencia de las 79 entradas de la ruta de clases de Fabric y las 108 de Forge, las clases principales, las carpetas de juego independientes y un solo destino de Quick Play. Las evidencias locales son `artifacts/phase073/smoke/play.png` y `artifacts/phase073/smoke/verification.json`.

No se inició Minecraft ni se modificaron Aternos o `.minecraft`. No se publicó el código del launcher. La rama local `feature/fase-07` conserva los cambios sin commit. Queda por validar en juego la carga de Fabric API y la entrada al servidor con esta compilación. Forge se ha validado hasta construir el proceso, sin probar un servidor Forge.

## 2026-12-16 · Fase 07.2 aprobada (registro anterior)

**07.1 aprobada.** El administrador confirmó que entró a Arkeology desde PineconeMC y que el servidor funcionaba. Esta validación corresponde al servidor de Aternos con Fabric 1.21.1. La conexión desde GCraft sigue pendiente.

### Perfiles y cuentas

- Al abrir la ventana se solicita un nombre en modo offline. El último nombre local se ofrece para confirmar o sustituir. Se puede volver mediante **Cambiar perfil**. El formulario admite nombres de 3 a 16 caracteres y funciona sin red ni contraseña.
- El panel se abre tras confirmar. Se mantienen la ruta de GCraft y el formato del archivo de perfil. Si falla el almacenamiento, se puede continuar sin guardar. No se modificó `.minecraft`.
- El adaptador de Microsoft se conserva en el proyecto. Esta compilación no lo activa, ni siquiera si se definen las antiguas variables de entorno. GCraft no solicita una contraseña ni una cuenta al confirmar el perfil.
- **Jugar** usa el perfil offline nativo de CmlLib.Core exclusivamente para `Arkeology.aternos.me:34929` con Minecraft 1.21.1. Al cambiar de perfil o cerrar la aplicación se descarta la selección. El catálogo no puede sustituir ese destino. Un nombre de jugador no acredita identidad ni licencia.
- Si no hay instancias, al pulsar **Jugar** GCraft crea la instancia **Arkeology**. Si ya existe una activa, la conserva. Se puede cancelar la preparación de Minecraft Vanilla y Java 21. El cliente de esta fase requiere que el servidor acepte Vanilla sin mods obligatorios.

### Verificación de la fase 07.2

| Configuración | Errores de compilación | Advertencias | Pruebas correctas | Fallidas | Omitidas |
| --- | ---: | ---: | ---: | ---: | ---: |
| Debug | 0 | 0 | 207 de 207 | 0 | 0 |
| Release | 0 | 0 | 207 de 207 | 0 | 0 |

- Se restauraron `CmlLib.Core.Auth.Microsoft 3.5.2` y `Microsoft.Identity.Client 4.93.0` en el adaptador con .NET 10 y CmlLib.Core 4.1.0. La consulta de NuGet para GCraft.Minecraft no informó vulnerabilidades conocidas en las dependencias directas o transitivas.
- Las pruebas sin red simularon las respuestas de Xbox y Minecraft, con y sin licencia. También verificaron cancelación, caducidad, revocación, cambio de perfil, dos identidades del mismo nombre y permisos locales por destino. Por decisión del administrador, la prueba con una cuenta Microsoft real queda fuera de los criterios de cierre de la fase 07.2. La opción sigue oculta.
- La primera revisión del formulario dejó nueve comprobaciones WPF en `artifacts/phase072-check/`. Tras habilitar el destino local se añadieron cinco casos automatizados que prueban la selección del nombre y el servidor, la creación y reutilización de instancias, el fallo de instalación y las cancelaciones.
- La comprobación WPF actual se ejecutó con un perfil temporal, índices de prueba locales y la instalación real de `artifacts/integration-test/`. Se pulsó **Jugar** mediante su comando, se verificaron 4.366 archivos (1.023.451.950 bytes) y se construyó el proceso con el nombre de prueba, la carpeta aislada y un único destino de Quick Play. La prueba interceptó la solicitud antes de ejecutar Java. Capturas e informe en `artifacts/phase072-arkeology/profile.png`, `play.png` y `verification.json`, excluidos de Git.

**Acceso de amigos a Arkeology.** La [lista blanca de Aternos](https://support.aternos.org/en/1074-using-a-whitelist-allowlist) permite filtrar los nombres sin una contraseña adicional. Se activa en **Opciones → Lista blanca** y se administra en **Jugadores → Lista blanca**. Con Cracked activo alguien puede elegir el nombre de un amigo. Esta lista no verifica la identidad del jugador ni proporciona una sesión a GCraft. No se comprobó ni modificó la lista del servidor.

No se cambió el catálogo, no se ejecutó Minecraft ni se contactó con Arkeology desde GCraft. Se mantiene la rama local `feature/fase-07` sin nuevo commit ni publicación. La fase 07.3 sigue sin iniciar.

## 2026-12-16 · Fase 07 iniciada, conexión directa pendiente de validación en juego

El commit local `2da961d` registra la fase 06 aprobada en `feature/fase-06`. Los cambios de conexión directa permanecen sin commit en `feature/fase-07`. No se publicó el launcher ni se modificó el catálogo público. La fase 08 sigue sin iniciar.

### Alcance y límites

- Core comprueba el destino seleccionado, la procedencia del catálogo, la instancia activa, la compatibilidad de Vanilla 1.21.1 con Java 21 y el perfil. WPF muestra los requisitos pendientes en **Jugar en servidor**, evita inicios simultáneos y permite cancelar la preparación.
- El adaptador de Minecraft vuelve a comprobar la firma del inventario y los archivos instalados. Prepara el proceso con CmlLib.Core 4.1.0 y un único argumento de Quick Play para el host y el puerto del servidor. Solo inicia el cliente si obtiene una sesión autorizada y la política sigue permitiendo el uso del perfil. No se agregaron dependencias.
- **La aplicación aún no permite jugar.** Se conserva la política que deniega por defecto el uso del perfil local y no hay un proveedor de sesiones autorizado configurado. Los servidores ficticios de `example.org` y los catálogos recuperados de caché se pueden consultar, pero no habilitan el inicio. No se implementó autenticación.

### Verificaciones de la fase 07

| Configuración | Compilación | Pruebas correctas | Fallidas | Omitidas |
| --- | --- | ---: | ---: | ---: |
| Debug | 0 errores, 0 advertencias | 188 | 0 | 0 |
| Release | 0 errores, 0 advertencias | 188 | 0 | 0 |

Se ejecutaron `dotnet build GCraft.Launcher.slnx -c <configuración> --no-restore -m:1` y `dotnet test --solution GCraft.Launcher.slnx -c <configuración> --no-build --no-restore`. Las 22 pruebas nuevas cubren los requisitos de conexión, la selección, la cancelación, la revocación de permisos, la falta de sesión, la verificación fallida y los argumentos del proceso. Dos casos iniciales fallaron porque CmlLib rechazó una sesión vacía al construir el proceso. Se corrigieron los datos sintéticos de prueba y dos advertencias del analizador de xUnit.

En una prueba independiente se consultó por HTTPS el catálogo firmado de GitHub y se abrió WPF fuera de pantalla con una instancia temporal. Se reutilizaron los tres descriptores oficiales de la fase 04 y se verificaron localmente 4.366 archivos (1.023.451.950 bytes). El botón permaneció deshabilitado para ambos ejemplos. En el comprobador se invocó por separado el constructor de procesos con datos sintéticos en memoria y se comprobó que preparaba `--quickPlayMultiplayer norte.example.org:25565` y `--quickPlayMultiplayer sur.example.org:25566`, cada uno en su propio proceso sin iniciar. Se confirmaron la ruta de Java, las bibliotecas compartidas y la carpeta de juego aislada.

Las evidencias locales `artifacts/phase07-check/connection.png` y `artifacts/phase07-check/verification.json` están excluidas de Git. No se ejecutaron Java ni Minecraft, no se modificó `.minecraft` y no se contactó con los servidores de juego.

**Pendiente para validar la conexión de extremo a extremo.** Se necesita una política de autorización de confianza, un proveedor de sesión con licencia válida, un servidor real compatible y encendido, y autorización para ejecutar Minecraft y probar la entrada al servidor.

## 2026-12-16 · Fase 06 aprobada, catálogo público de prueba

El commit local `df62782` registra la fase 05 aprobada en `feature/fase-05`. La fase 06 se implementó y validó en `feature/fase-06`. El launcher permanece local y sin remotos. Solo se publicó el catálogo de prueba autorizado en un repositorio independiente.

### Catálogo de servidores

- Core define el modelo, las reglas de validación y el contrato de consulta. Infrastructure obtiene el JSON y su firma desde un origen HTTPS permitido, aplica los límites de tiempo y tamaño, comprueba la firma y valida el esquema 1. No se añadieron paquetes ni se modificó el módulo de Minecraft.
- La ventana WPF consulta el catálogo al iniciar si hay configuración. Permite actualizar, cancelar y elegir un servidor para consultar su dirección, puerto y versión. La selección se mantiene por identificador al actualizar durante la sesión.
- La caché se separa por origen y clave pública, se reemplaza tras validar los datos y se vuelve a verificar si falla la red. La aplicación distingue una copia local de una respuesta remota y conserva la lista anterior ante errores de validación.

### Verificación de la fase 06

| Configuración | Compilación | Pruebas correctas | Fallidas | Omitidas |
| --- | --- | ---: | ---: | ---: |
| Debug | 0 errores, 0 advertencias | 166 | 0 | 0 |
| Release | 0 errores, 0 advertencias | 166 | 0 | 0 |

Se ejecutaron `dotnet build GCraft.Launcher.slnx -c <configuración> --no-restore -m:1` y `dotnet test --solution GCraft.Launcher.slnx -c <configuración> --no-build --no-restore`. Las 40 pruebas adicionales cubren datos inválidos, orígenes y redirecciones, firmas con claves efímeras, alteraciones, límites, cancelación, tiempos de espera, caché, selección y errores de interfaz. El transporte HTTP fue simulado.

En una ventana WPF fuera de pantalla, una fuente de prueba cargó los dos servidores ficticios de [catalog.example.json](catalog.example.json). Se seleccionó **Construcción Sur** y se comprobó que, al simular una recarga desde caché, la selección seguía mostrando `sur.example.org:25566` y Minecraft 1.21.1. Captura e informe locales en `artifacts/phase06-check/catalog.png` y `artifacts/phase06-check/verification.json`, excluidos de Git.

### Validación real con GitHub

Se creó [GusConZ/GCraft.Catalog](https://github.com/GusConZ/GCraft.Catalog) como repositorio público. Contiene únicamente `README.md`, `catalog.json` y `catalog.json.sig`. Los dominios de los servidores son ficticios. La clave privada efímera solo existió en memoria. El [perfil opcional CatalogoPrueba](../src/GCraft.App/Properties/launchSettings.json) conserva la clave pública y la URL de la rama `main`. El [README](../README.md) explica cómo reproducir la prueba.

| Revisión pública | Contenido | SHA-256 del JSON descargado |
| --- | --- | --- |
| [847eedb](https://github.com/GusConZ/GCraft.Catalog/commit/847eedbed21875e14757727c7c4e7e2a809f80a8) | Exploración Norte, 198 bytes | `2087d3aad7e52d9d2d01678f60810a1b0d254df8681fc1ab77fd0e1c9fff7170` |
| [2b70f67](https://github.com/GusConZ/GCraft.Catalog/commit/2b70f67887741baa86e87ec8131a719710d4f5d5) | Exploración Norte y Construcción Sur, 354 bytes | `66a1987f4036d849dc4fea955f3ee506d8404b84c1280586180343dbff28c772` |

Un comprobador local abrió la ventana WPF fuera de pantalla con `RemoteServerCatalog`, `CatalogViewModel` y una carpeta de datos aislada. Descargó por HTTPS el primer catálogo desde `main` y el segundo desde la URL del commit. Las dos firmas ECDSA de 64 bytes fueron válidas y se cotejaron el JSON y la firma de cada copia en caché con los originales, byte por byte.

Tras el segundo commit, la primera consulta a `main` aún recibió la versión firmada de un servidor. La respuesta de GitHub indicó un acierto de caché HTTP con `max-age=300`. A las 16:10:32 de Bolivia, una consulta independiente obtuvo HTTP 200 para el nuevo JSON y la firma, mientras que el cliente WPF aún recibía la primera versión. Al repetir la prueba a las 16:11:42, WPF recibió ambos servidores desde la misma [URL de main](https://raw.githubusercontent.com/GusConZ/GCraft.Catalog/main/catalog.json), actualizó su caché y mantuvo seleccionado **Construcción Sur** al volver a consultar. El comprobador usó una copia idéntica del perfil `CatalogoPrueba`.

Se simuló la pérdida de red únicamente en el proceso de prueba. En ambas revisiones GCraft recuperó los datos previamente descargados, verificó la firma y mostró el aviso de copia local. Una comprobación independiente con la clave pública del perfil aceptó cada JSON con su firma y rechazó las dos combinaciones cruzadas.

Los informes JSON y las capturas PNG están en `artifacts/phase06-live/`, excluidos de Git. Los nombres son `first` para la primera descarga, `pinned` para la consulta por commit, `second` para la segunda descarga de `main` y `offline-first` y `offline` para las recuperaciones desde caché.

Se repitieron la compilación y las 166 pruebas en Debug y Release tras agregar el perfil. Los resultados se mantuvieron sin errores, advertencias ni omisiones. No se inició Minecraft ni se estableció conexión con los servidores de juego.

## 2026-12-16 · Fase 05 aprobada, instancias locales

El commit local `ccc5cea` registra la fase 04 aprobada en `feature/fase-04`. La fase 05 se implementó y verificó el 15 de diciembre en `feature/fase-05`.

### Instancias locales

- La ventana WPF permite crear y activar instancias de Vanilla 1.21.1, cambiar entre ellas y recuperar la última selección. El gestor rechaza nombres inválidos o duplicados.
- Core define el modelo y los contratos. Infrastructure guarda los metadatos en `Instances/<id>/instance.json` y la selección en `Instances/active.json`. Cada carpeta `game` mantiene separados mundos, capturas, recursos, configuración y registros. La aplicación usa `%LOCALAPPDATA%/GCraft` como raíz y las pruebas inyectan rutas del repositorio.
- El gestor de Minecraft asocia la instancia activa a una instalación verificada compatible con Minecraft 1.21.1 y Java 21. Las instancias comparten los binarios. No se añadieron dependencias.

### Verificación de la fase 05

- La solución compiló en Debug y Release con 0 advertencias y 0 errores. Pasaron 126 de 126 pruebas en cada configuración, sin omisiones. Se añadieron 33 pruebas. El total se distribuye en Core (29), Infrastructure (30), Minecraft (56) y App (11). En Debug se ejecutaron los cuatro ensamblados directamente y en Release se usó `dotnet test --solution GCraft.Launcher.slnx -c Release --no-build --no-restore`.
- En la primera ejecución de Debug falló de forma intermitente `SuccessfulVerificationAllowsRepeatingTheCheck`. Sin contexto de interfaz, una notificación tardía de progreso podía sobrescribir el resultado final. Se corrigió la entrega de progreso y se repitieron además las 11 pruebas de App tres veces con éxito.
- En una ventana WPF fuera de pantalla se crearon **Exploración** y **Construcción** bajo `artifacts/phase05-check/`. Se escribió un archivo de prueba en `saves` de Exploración y se comprobó que no aparecía en Construcción. Al volver a activar Exploración y cargar un gestor nuevo, se conservaron la selección y el archivo.
- Se leyeron con CmlLib.Core los metadatos de la instalación de la fase 04 en `artifacts/integration-test/` y se comprobó la presencia de `javaw.exe`. Ambas instancias resolvieron la misma instalación y directorios de juego distintos. No se repitió el cálculo completo de hashes, no se ejecutaron Java ni Minecraft y no se modificó `.minecraft`.
- La captura `artifacts/phase05-check/instances.png` y el informe `artifacts/phase05-check/verification.json` quedan disponibles localmente y excluidos de Git.

## 2026-12-15 · Fase 04 aprobada, instalación real verificada

El commit local `b218c8d` registra la fase 03 aprobada en `feature/fase-03`. El instalador se desarrolló en `feature/fase-04`. No se configuraron remotos ni se publicó contenido.

### Alcance

- Core define los contratos de instalación y descarga, el progreso y el resultado. Continúa sin referencias a WPF ni a proveedores externos.
- Infrastructure limita las descargas a orígenes HTTPS permitidos, sin redirecciones automáticas ni cookies. Minecraft coordina lectura asíncrona, cancelación, límites de tiempo y progreso por archivo y por bytes.
- El instalador para Windows x64 valida la firma del manifiesto de GCraft, el esquema, las rutas, los tamaños y los hashes SHA-256. Comprueba el identificador de Minecraft, el componente de Java y la versión principal del runtime. El [README del módulo](../src/GCraft.Minecraft/README.md) describe el formato provisional.
- El instalador mueve el directorio temporal al destino definitivo solo tras verificar los archivos. Si hay un error o una cancelación, descarta el intento. Conserva cualquier destino preexistente. No se añadieron paquetes ni se modificaron perfiles.

### Prueba real de Minecraft 1.21.1 Vanilla y Java 21

El [índice de versiones de Mojang](https://piston-meta.mojang.com/mc/game/version_manifest_v2.json) identificó el [descriptor de Minecraft 1.21.1](https://piston-meta.mojang.com/v1/packages/d880a18e33c5cd5b89d659ea9534e2e401e65d42/1.21.1.json). Declara Java 21 y el componente `java-runtime-delta`. El [índice de Java](https://launchermeta.mojang.com/v1/products/java-runtime/2ec0cc96c44e5a76b9c8b7c39df7210883d12871/all.json) proporcionó el paquete `21.0.13.1-1` para Windows x64. El archivo `release` instalado declara `JAVA_VERSION="21.0.13.1"`.

1. Se descargaron desde los orígenes oficiales 4.159 objetos únicos (1.022.955.211 bytes) a `artifacts/integration-test/objects/`. Se cotejaron los tamaños y los identificadores SHA-1 de Mojang, se calcularon los SHA-256 y se firmó el manifiesto local de prueba con una clave efímera.
2. El comprobador de consola ejecutó el instalador de GCraft entre las 19:00:20 y las 19:01:49 de Bolivia. Reutilizó la caché inicial, consultó los índices oficiales por HTTPS y obtuvo las bibliotecas restantes. El lector de CmlLib.Core confirmó la compatibilidad de la versión. Los 89 segundos corresponden a la instalación con caché preparada.
3. Una lectura independiente desde disco confirmó los tamaños y SHA-256 de los 4.366 archivos (1.023.451.950 bytes). Se abrió el JAR como ZIP para comprobar que contiene `net/minecraft/client/main/Main.class`. Se encontraron 0 enlaces y 0 directorios de preparación pendientes.
4. En la ventana WPF fuera de pantalla se invocó la cancelación y luego se repitió la verificación de la instalación existente hasta el 100 %. Se comprobó la actualización de archivos, bytes, porcentaje y estado de los botones.

| Contenido instalado | Archivos |
| --- | ---: |
| Cliente JAR y descriptor | 2 |
| Bibliotecas para Windows según las reglas del descriptor | 70 |
| Runtime de Java | 402 |
| Objetos de recursos, índice 17 y configuración de registro | 3.892 |

**Evidencias locales** — Bajo `artifacts/integration-test/` están `verification.json`, `installation.json`, `installation.sig`, `installation.spki` y las capturas `before.png`, `during.png` y `verified.png`. El directorio final es `Runtime/b6a04142d05a2e98ca6d3aa8848ec2f4107f53785c5940f32b45a4f66064c57a/`. El nombre corresponde al SHA-256 del manifiesto. Git excluye los artefactos y los binarios descargados.

Para repetir la comprobación desde la raíz, ejecutar `dotnet run --project tools/GCraft.InstallCheck -c Release`. La verificación de un destino existente es de solo lectura y requiere HTTPS para consultar los tres descriptores fijados.

### Resultados automatizados

| Verificación | Compilación de 8 proyectos | Core | Infrastructure | Minecraft | App | Total |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Debug, ejecución directa de los ensamblados | 0 errores, 0 advertencias | 15 | 20 | 50 | 8 | 93 correctas |
| Release, `dotnet test --solution GCraft.Launcher.slnx -c Release --no-build --no-restore` | 0 errores, 0 advertencias | 15 | 20 | 50 | 8 | 93 correctas |

En cada configuración hubo 0 fallos y 0 omisiones. Los 48 casos nuevos desde la fase 03 cubren orígenes, firmas, archivos alterados, rutas, versiones incompatibles, progreso, cancelación, fallos simulados, conservación de archivos anteriores, verificación repetida y el ViewModel. La suite automatizada usa datos sintéticos. La instalación real se realizó aparte.

**Límites de la prueba** — No se modificó `.minecraft`, no se instaló Java globalmente ni se ejecutaron Java o el cliente. La firma es local para este inventario. Para producción quedan pendientes la clave de confianza y su rotación.

## 2026-12-15 · Fase 03 aprobada

El commit local `3121fc4` registra la fase 02 aprobada en `feature/fase-02`. El perfil local se desarrolló en `feature/fase-03`. No hay remotos configurados ni publicaciones.

### Perfil local

- La ventana WPF permite editar, validar y guardar el nombre de jugador. El ViewModel recibe el almacenamiento y la política de autorización mediante interfaces. Deshabilita la edición durante las operaciones y permite reintentar ante errores de escritura.
- Core acepta provisionalmente nombres de 3 a 16 caracteres con letras ASCII, dígitos y guion bajo. Para crear un perfil con el nombre guardado se requiere una decisión favorable de `ILocalProfilePolicy` para el entorno actual.
- Infrastructure conserva solo el nombre y la versión del esquema en `%LOCALAPPDATA%\GCraft\Config\local-profile.json`. Rechaza archivos incompatibles, enlaces y campos desconocidos. Escribir un permiso en el JSON no habilita un perfil.
- Se añadió `GCraft.App.Tests` para comprobar el ViewModel. No se agregaron paquetes externos ni se modificó el adaptador de Minecraft.

### Resultados

| Verificación | Compilación de 8 proyectos | Core | Infrastructure | Minecraft | App | Total |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Debug, ejecución directa de los ensamblados | 0 errores, 0 advertencias | 15 | 10 | 16 | 4 | 45 correctas |
| Release, `dotnet test --solution GCraft.Launcher.slnx -c Release --no-build --no-restore` | 0 errores, 0 advertencias | 15 | 10 | 16 | 4 | 45 correctas |

En cada configuración hubo 0 fallos y 0 omisiones. Las 26 pruebas nuevas cubren nombres, permisos y revocación simulados, persistencia, conservación de archivos inválidos, cancelación y comportamiento del ViewModel. Las pruebas usaron carpetas temporales dentro del proyecto y datos ficticios. No se inspeccionó visualmente la ventana.

**Pendiente de definición** — La fuente de confianza que autoriza el uso de perfiles locales en cada entorno. Por defecto la aplicación permite guardar la preferencia y mantiene el perfil inactivo. No se generan sesiones ni se acredita la propiedad del juego.

## 2026-12-15 · Fase 02 aprobada

El primer commit local `23a4e68` guarda los 36 archivos de la fase 01 aprobada en `feature/fase-01`. El adaptador de la fase 02 se desarrolló en `feature/fase-02`. No se configuraron remotos ni se publicó contenido.

### Adaptador de Minecraft

- Core define `IMinecraftVersionReader` y `MinecraftVersionInfo` sin paquetes externos ni referencias a WPF. `GCraft.Minecraft` implementa `CmlLibVersionReader` y mantiene Core como única referencia a otro proyecto.
- Se restauró CmlLib.Core 4.1.0 desde NuGet y se comprobó la lectura con su ensamblado `net8.0` en .NET 10. Las dependencias transitivas resueltas son CmlLib.Core.Commons 4.0.0, LZMA-SDK 19.0.0 y SharpZipLib 1.4.2.
- El lector recibe un flujo local, admite cancelación y devuelve identificador, tipo y versión principal de Java si figura en el descriptor. El análisis se ejecuta fuera del hilo de la interfaz. Se rechazan entradas inválidas, propiedades duplicadas y documentos de más de 2 MiB.
- Se añadió `GCraft.Minecraft.Tests` a la solución. Las pruebas usan descriptores sintéticos en memoria, sin consultar servidores ni acceder a una instalación del juego.

### Verificación

| Configuración | Compilación de 7 proyectos | Core | Infrastructure | Minecraft | Total |
| --- | --- | ---: | ---: | ---: | ---: |
| Debug, ejecución directa de los ensamblados | 0 errores, 0 advertencias | 2 | 1 | 16 | 19 correctas |
| Release, `dotnet test --solution GCraft.Launcher.slnx -c Release --no-build --no-restore` | 0 errores, 0 advertencias | 2 | 1 | 16 | 19 correctas |

En ambas configuraciones hubo 0 fallos y 0 omisiones. Se comprobaron la conversión de datos, los requisitos de Java ausentes o inválidos, la conservación del flujo, el límite de tamaño y la cancelación antes y durante la lectura. No quedan bloqueos técnicos para esta entrega.

Al cierre de la fase 02 el lector aún no tenía un consumidor en WPF. Los perfiles, la autenticación, la instalación y el lanzamiento quedaron fuera del alcance del adaptador.

## 2026-12-15 · Fases 00 y 01 completadas

Al cierre de la fase 01 quedaba pendiente la aprobación para iniciar el adaptador de Minecraft.

### Entorno y compatibilidad

- Windows 10 Pro x64, compilación 19045.6466. Git 2.50.0.windows.1, SDK .NET 10.0.403, MSBuild 18.9.15 y Microsoft.WindowsDesktop.App 10.0.14.
- Se comprobaron `git --version`, `dotnet --info` y `dotnet new list wpf`. Una aplicación temporal de la plantilla WPF compiló en Release con 0 errores y 0 advertencias.
- NuGet calcula compatibilidad de [CmlLib.Core 4.1.0](https://www.nuget.org/packages/CmlLib.Core) con `net10.0` a partir de sus destinos, entre ellos `net8.0`. [Velopack 1.2.161](https://www.nuget.org/packages/Velopack/1.2.161) incluye `net10.0`. La revisión se limitó a los metadatos. Ambos paquetes siguen sin instalar ni fijar.

### Solución y pruebas

- Git local inicializado en `feature/fase-01`, sin commits ni remotos al cierre de la sesión.
- `GCraft.Launcher.slnx` contiene App, Core, Minecraft, Infrastructure y los proyectos de pruebas de Core e Infrastructure. App muestra una ventana WPF mínima con MVVM. Las tres bibliotecas quedan sin lógica funcional.
- Las referencias resueltas coinciden con [ARCHITECTURE.md](ARCHITECTURE.md). App referencia las tres bibliotecas. Minecraft e Infrastructure solo referencian Core. Core no referencia otros proyectos. Cada proyecto de pruebas referencia su módulo. No hay ciclos ni paquetes NuGet de producción.
- Único paquete directo de pruebas `xunit.v3.mtp-v2` 4.0.4. Configuración compartida de pruebas en `tests/Directory.Build.props` y selección del ejecutor en `global.json`.

| Verificación | Resultado |
| --- | --- |
| Compilación de los seis proyectos en Debug y Release | 0 errores y 0 advertencias en ambas configuraciones |
| `dotnet test --solution GCraft.Launcher.slnx -c Release --no-build --no-restore` | 3 correctas, 0 fallidas, 0 omitidas |
| Ejecución directa de los dos ensamblados de pruebas en Debug | 2 correctas en Core y 1 en Infrastructure |

Las pruebas inspeccionan las declaraciones de los archivos `.csproj`. Comprueban el aislamiento de Core frente a referencias a proyectos y paquetes, la ausencia de WPF en Core y la referencia exclusiva de Infrastructure a Core entre los proyectos. La validación de WPF cubrió la compilación, sin abrir la ventana.

### Incidencias resueltas

El entorno aislado rechazó la conexión a NuGet y la comunicación local entre procesos de `dotnet test`. La restauración y la ejecución en Release finalizaron correctamente con los permisos correspondientes. Las cachés de esta sesión se dirigieron a `artifacts/`, excluido de Git. No quedan bloqueos técnicos para la fase 01.

## Registro inicial de planificación

Fase 00 pendiente de validación local. Paquete de planificación creado.
No existe solución compilable, repositorio remoto ni dependencias instaladas verificadas.
Siguiente tarea: comprobar entorno y crear solución mínima según PROMPT-CODEX.md.
Registrar por tarea: fecha, cambios, compilación, pruebas, bloqueos y siguiente paso.
