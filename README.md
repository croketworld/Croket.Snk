# Croket.Snk

[Español (es-ES)](#español-es-es) · [English (en-GB)](#english-en-gb)

## Español (es-ES)

`croket-snk` firma ensamblados de .NET (`.dll` y `.exe`) con un nombre seguro (*strong name*). Sirve para un archivo ya compilado, aunque no tengas su proyecto. Funciona en Windows, Linux y macOS.

![croket-snk firma y comprueba un ensamblado](docs/images/consola-es.png)

- **Firma** un ensamblado, comprueba que la firma nueva es válida y guarda una copia `.bak` del original.
- **Comprueba** cualquier ensamblado: versión, atributos y si su contenido es el que se firmó.
- **Crea la clave** si no tienes una y la guarda para usarla otra vez.
- **No reemplaza nada sin permiso:** ni una clave guardada, ni la identidad de un ensamblado ya firmado.
- **Conserva los símbolos** de depuración (PDB portable), incluidos o en un archivo aparte.
- **Español e inglés**, menú, salida en JSON y registro en un archivo.

### Descargar

En la página de [descargas](https://github.com/croketworld/Croket.Snk/releases/latest) hay un archivo para Windows y otro para Linux, los dos de 64 bits (x64). No se instalan y no necesitan .NET.

- **Windows:** extrae `Croket.Snk-<versión>-win-x64.zip` en una carpeta y abre una consola en ella. El programa es `croket-snk.exe`; déjalo junto a los demás archivos, porque los necesita.
- **Linux:** extrae el archivo y ejecuta el programa:

```bash
tar -xzf Croket.Snk-*-linux-x64.tar.gz
cd Croket.Snk-*-linux-x64
./croket-snk --version
```

En Linux hace falta la biblioteca `libicu`, que casi todas las distribuciones ya traen.

Los programas no llevan firma digital, así que Windows puede avisar de que no conoce al editor. Con `SHA256SUMS.txt` puedes comprobar que la descarga está completa.

### Compilar e instalar desde el código

Necesitas el [SDK de .NET 11](https://dotnet.microsoft.com/download/dotnet/11.0).

```console
git clone https://github.com/croketworld/Croket.Snk.git
cd Croket.Snk
dotnet pack Croket.Snk --configuration Release --output paquete
dotnet tool install --global CroketWorld.Snk --add-source ./paquete
```

### Usar

```console
# Ver un ensamblado y comprobar su firma, sin escribir nada
croket-snk --verify MiBiblioteca.dll

# Ver qué haría al firmar
croket-snk MiBiblioteca.dll --sign --dry-run

# Firmar
croket-snk MiBiblioteca.dll --sign

# Firmar con una clave que ya tienes
croket-snk MiBiblioteca.dll --sign --key MiClave.snk
```

Sin argumentos se abre un menú. El [manual en PDF](docs/Croket.Snk-manual-es.pdf) explica todos los pasos.

| Opción | Qué hace |
| --- | --- |
| `--verify` | Muestra el ensamblado y comprueba su firma, sin escribir nada. |
| `--sign` | Firma el ensamblado. |
| `--key <ruta>` | Archivo de clave. Si no lo indicas, junto al ensamblado y con su nombre. |
| `--container <nombre>` | Nombre con el que se guarda la clave. Si no lo indicas, el del ensamblado. |
| `--scope <machine\|user>` | Guarda la clave para todo el equipo o solo para ti. Si no lo indicas, para todo el equipo, y necesitas permisos de administración. |
| `--bits <1024\|2048\|4096>` | Tamaño de una clave nueva. Si no lo indicas, 2048. |
| `--force-key` | Crea una clave nueva aunque ya haya un archivo. El anterior queda como `.bak`. |
| `--force-register` | Reemplaza la clave guardada aunque sea otra. |
| `--force-rekey` | Cambia la firma de un ensamblado que ya tiene otra. |
| `--public-key-only` | Guarda también la clave pública. |
| `--store-only` | Guarda la clave nueva solo en el almacén, sin archivo `.snk`. |
| `--ask-password` | Pide la contraseña que cifra la clave guardada en Linux y macOS. También sirve la variable `CROKET_SNK_PASSWORD`. |
| `--no-backup` | No deja la copia del original. |
| `--dry-run` | Muestra lo que haría, sin escribir nada. |
| `--json`, `--silent`, `--log <archivo>` | Resultado en JSON, solo los errores o añadido a un archivo. |
| `--lang <es\|en>` | Idioma. Si no lo indicas, el del sistema. |
| `--menu`, `--support`, `--version`, `--help` | Menú, página para informar de un problema, versión y ayuda. |

Sin `--sign` ni `--verify`, el programa crea y guarda la clave, pero no cambia el ensamblado.

La orden devuelve `0` si todo ha ido bien, `1` si algo ha fallado o la firma no es válida, y `2` si las opciones no son correctas.

### Cuidado con las claves

- El archivo `.snk` contiene la clave privada sin cifrar, porque ese formato no admite cifrado. No lo subas a un repositorio público. Con `--store-only` no se crea.
- En Windows la clave se guarda en el almacén de claves del sistema. En Linux y macOS se guarda cifrada con tu contraseña (PKCS#8, AES-256); sin contraseña no se guarda. Si la olvidas, no se puede recuperar.
- `--force-register` reemplaza la clave del almacén de Windows para siempre. Guarda antes su `.snk`.
- Si cambias la clave de un ensamblado, los programas que lo usan dejan de encontrarlo hasta que los compiles otra vez.
- Un nombre seguro identifica un ensamblado, pero no demuestra que sea de confianza. No sustituye a una firma con certificado.

### Límites

No firma ensamblados con código nativo, como los mixtos o los publicados con ReadyToRun: al reescribirlos perderían ese código. El programa avisa y no los cambia. Firma el archivo antes de publicarlo.

Probado en Windows 11 y Ubuntu 24.04. En macOS no se ha probado.

### Desarrollo

```console
dotnet test Croket.Snk.slnx
```

`Croket.Snk.Core` lee, firma y guarda las claves. `Croket.Snk` es la consola. Las pruebas usan el almacén de claves real, con nombres propios que borran al terminar. Las que abren el navegador solo funcionan con `CROKET_SNK_REAL=1`: úsalas en un Windows desechable. GitHub las pasa en cada cambio.

### Licencia

[MIT](LICENSE.txt). Usa [Mono.Cecil](https://github.com/jbevain/cecil) y bibliotecas de .NET, también MIT. Sus avisos están en [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

---

## English (en-GB)

`croket-snk` signs .NET assemblies (`.dll` and `.exe`) with a strong name. It works with a compiled file, even if you do not have its project. It runs on Windows, Linux and macOS.

![croket-snk signs and checks an assembly](docs/images/console-en.png)

- **Signs** an assembly, checks that the new signature is valid and keeps a `.bak` copy of the original.
- **Checks** any assembly: version, attributes and whether its content is what was signed.
- **Creates the key** if you do not have one, and stores it so that you can use it again.
- **Replaces nothing without permission:** neither a stored key nor the identity of a signed assembly.
- **Keeps the debugging symbols** (portable PDB), embedded or in a separate file.
- **Spanish and English**, a menu, JSON output and a log file.

### Download

The [downloads](https://github.com/croketworld/Croket.Snk/releases/latest) page has one file for Windows and one for Linux, both 64-bit (x64). There is nothing to install and they do not need .NET.

- **Windows:** extract `Croket.Snk-<version>-win-x64.zip` to a folder and open a console in it. The program is `croket-snk.exe`; keep it with the other files, because it needs them.
- **Linux:** extract the file and run the program:

```bash
tar -xzf Croket.Snk-*-linux-x64.tar.gz
cd Croket.Snk-*-linux-x64
./croket-snk --version
```

On Linux you need the `libicu` library, which almost every distribution already has.

The programs are not digitally signed, so Windows may warn that it does not know the publisher. Use `SHA256SUMS.txt` to check that your download is complete.

### Build and install from the source code

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0).

```console
git clone https://github.com/croketworld/Croket.Snk.git
cd Croket.Snk
dotnet pack Croket.Snk --configuration Release --output package
dotnet tool install --global CroketWorld.Snk --add-source ./package
```

### Use

```console
# Show an assembly and check its signature, without writing anything
croket-snk --verify MyLibrary.dll

# See what signing would do
croket-snk MyLibrary.dll --sign --dry-run

# Sign
croket-snk MyLibrary.dll --sign

# Sign with a key that you already have
croket-snk MyLibrary.dll --sign --key MyKey.snk
```

Without arguments a menu opens. The [PDF manual](docs/Croket.Snk-manual-en.pdf) explains every step.

| Option | What it does |
| --- | --- |
| `--verify` | Shows the assembly and checks its signature, without writing anything. |
| `--sign` | Signs the assembly. |
| `--key <path>` | Key file. By default, next to the assembly and with its name. |
| `--container <name>` | Name used to store the key. By default, that of the assembly. |
| `--scope <machine\|user>` | Stores the key for the whole computer or only for you. By default, for the whole computer, which needs administrator permission. |
| `--bits <1024\|2048\|4096>` | Size of a new key. Default: 2048. |
| `--force-key` | Creates a new key even if there is a file. The previous one is kept as `.bak`. |
| `--force-register` | Replaces the stored key even if it is another one. |
| `--force-rekey` | Changes the signature of an assembly that already has another one. |
| `--public-key-only` | Also saves the public key. |
| `--store-only` | Keeps a new key only in the store, without a `.snk` file. |
| `--ask-password` | Asks for the password that encrypts the stored key on Linux and macOS. The `CROKET_SNK_PASSWORD` variable works too. |
| `--no-backup` | Does not keep the copy of the original. |
| `--dry-run` | Shows what it would do, without writing anything. |
| `--json`, `--silent`, `--log <file>` | Result as JSON, only errors, or added to a file. |
| `--lang <es\|en>` | Language. By default, that of the system. |
| `--menu`, `--support`, `--version`, `--help` | Menu, page to report a problem, version and help. |

Without `--sign` or `--verify`, the program creates and stores the key, but does not change the assembly.

The command returns `0` if everything went well, `1` if something failed or the signature is not valid, and `2` if the options are wrong.

### Take care of your keys

- The `.snk` file contains the private key without encryption, because that format does not allow it. Do not upload it to a public repository. With `--store-only` it is not created.
- On Windows the key is stored in the system's key store. On Linux and macOS it is stored encrypted with your password (PKCS#8, AES-256); without a password it is not stored. If you forget it, it cannot be recovered.
- `--force-register` replaces the key in the Windows store for ever. Save its `.snk` first.
- If you change the key of an assembly, the programs that use it will not find it until you compile them again.
- A strong name identifies an assembly, but does not prove that it can be trusted. It does not replace a signature with a certificate.

### Limits

It does not sign assemblies with native code, such as mixed ones or those published with ReadyToRun: rewriting them would lose that code. The program tells you and does not change them. Sign the file before publishing it.

Tested on Windows 11 and Ubuntu 24.04. It has not been tested on macOS.

### Development

```console
dotnet test Croket.Snk.slnx
```

`Croket.Snk.Core` reads, signs and stores the keys. `Croket.Snk` is the console. The tests use the real key store, with names of their own that they delete at the end. Those that open the browser only work with `CROKET_SNK_REAL=1`: use them in a Windows that you can throw away. GitHub runs them in every change.

### Licence

[MIT](LICENSE.txt). It uses [Mono.Cecil](https://github.com/jbevain/cecil) and .NET libraries, also MIT. Their notices are in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).