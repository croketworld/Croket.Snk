---
title: Croket.Snk
subtitle: Manual de usuario · versión 0.0.1
lang: es-ES
---

# Qué hace

`croket-snk` firma ensamblados de .NET, es decir, archivos `.dll` y `.exe`, con un **nombre seguro**. Un nombre seguro identifica el ensamblado con una clave. Algunos programas y bibliotecas lo exigen para poder usarlo.

El programa trabaja con el archivo ya compilado, así que no necesitas su proyecto. También crea la clave, la guarda y comprueba las firmas.

Un nombre seguro no demuestra que un archivo sea de confianza. Para eso hace falta una firma con certificado, que es otra cosa.

# Descargar

En la página de [descargas](https://github.com/croketworld/Croket.Snk/releases/latest) hay un archivo para Windows y otro para Linux, los dos de 64 bits (x64). No se instalan y no necesitan .NET.

En Windows, extrae el archivo `.zip` en una carpeta y abre una consola en ella. Deja `croket-snk.exe` junto a los demás archivos, porque los necesita. Windows puede avisar de que no conoce al editor, porque el programa no lleva firma digital.

En Linux, abre una consola donde esté la descarga y escribe:

```
tar -xzf Croket.Snk-*-linux-x64.tar.gz
cd Croket.Snk-*-linux-x64
```

Los ejemplos de este manual usan `croket-snk`. Desde la carpeta del programa, escribe `.\croket-snk` en Windows o `./croket-snk` en Linux. Para comprobar que funciona, añade `--version`.

## Instalar desde el código

Así puedes escribir `croket-snk` en cualquier carpeta. Necesitas el [SDK de .NET 11](https://dotnet.microsoft.com/download/dotnet/11.0) y [Git](https://git-scm.com/downloads). Abre una consola y escribe:

```
git clone https://github.com/croketworld/Croket.Snk.git
cd Croket.Snk
dotnet pack Croket.Snk --configuration Release --output paquete
dotnet tool install --global CroketWorld.Snk --add-source ./paquete
```
# Firmar con el menú

Escribe `croket-snk` y pulsa Intro.

![Menú de croket-snk](../images/menu-es.png)

1. Elige **2** para ver qué haría el programa, sin cambiar nada.
2. Escribe la ruta del ensamblado. También puedes arrastrar el archivo a la consola.
3. Si ya tienes una clave, escribe la ruta de su archivo `.snk`. Si no, pulsa Intro: el programa crea una.
4. Si todo es correcto, elige **3** y repite los datos para firmar.

En Linux y macOS, el programa pide además una contraseña para guardar la clave cifrada. Si la dejas vacía, no la guarda y solo queda el archivo `.snk`.

# Firmar con órdenes

![Firma y comprobación de un ensamblado](../images/consola-es.png)

La clave se guarda para todo el equipo, y para eso hay que abrir la consola como administrador. Si prefieres guardarla solo para ti, añade `--scope user`. El menú la guarda siempre solo para ti.

| Quiero… | Escribo… |
| --- | --- |
| Ver un ensamblado y comprobar su firma | `croket-snk --verify MiBiblioteca.dll` |
| Ver qué haría, sin cambiar nada | `croket-snk MiBiblioteca.dll --sign --dry-run` |
| Firmar | `croket-snk MiBiblioteca.dll --sign` |
| Firmar varios a la vez | `croket-snk Una.dll Otra.dll --sign --key MiClave.snk` |
| Firmar con mi clave | `croket-snk MiBiblioteca.dll --sign --key MiClave.snk` |
| Crear solo la clave | `croket-snk MiBiblioteca.dll` |
| No dejar un archivo `.snk` | `croket-snk MiBiblioteca.dll --sign --store-only` |
| Usarlo desde otro programa | `croket-snk MiBiblioteca.dll --sign --json` |

## Entender el resultado

| Línea | Qué dice |
| --- | --- |
| estado | Cómo estaba el ensamblado antes de empezar. |
| clave | Archivo de la clave y si se acaba de crear. |
| contenedor | Nombre con el que se guarda la clave. |
| firma | Si se ha firmado y el **token**, que es la identidad corta de la clave. |
| copia | Copia del ensamblado original. |
| válida | Si el contenido es exactamente el que se firmó. |

# Cuidar las claves

- **Haz una copia de la clave.** Si la pierdes, no podrás publicar versiones nuevas con la misma identidad.
- **No publiques el archivo `.snk`.** Contiene la clave privada sin cifrar, porque ese formato no admite cifrado.
- **Windows** guarda la clave en el almacén de claves del sistema.
- **Linux y macOS** la guardan cifrada con tu contraseña. Usa `--ask-password` para escribirla. En procesos automáticos puedes usar la variable `CROKET_SNK_PASSWORD`. Si olvidas la contraseña, no se puede recuperar.

## Cambiar de clave

El programa no reemplaza una clave ni cambia la identidad de un ensamblado sin tu permiso:

| Opción | Qué permite |
| --- | --- |
| `--force-rekey` | Firmar un ensamblado que ya lleva otra clave. |
| `--force-key` | Crear una clave nueva aunque ya haya un archivo. El anterior queda como `.bak`. |
| `--force-register` | Reemplazar la clave guardada con ese nombre. En Windows, la anterior se pierde: guarda antes su `.snk`. |

Si cambias la clave de una biblioteca, los programas que la usan no la encontrarán hasta que los compiles otra vez.

# Volver atrás

Al firmar, el original queda junto al ensamblado, con la terminación `.bak`. Para recuperarlo, borra el archivo firmado y quita `.bak` del nombre de la copia. Si hay un archivo `.pdb.bak`, haz lo mismo con él.

# Si algo no va bien

| Qué pasa | Qué puedes hacer |
| --- | --- |
| La consola no encuentra `croket-snk` | Cierra la consola y abre otra. |
| «El ensamblado ya lleva otra clave» | Usa la clave original con `--key`, o acepta el cambio con `--force-rekey`. |
| «Ya guarda otra clave» | Elige otro nombre con `--container`. |
| «Está guardada con contraseña» | Añade `--ask-password`. |
| Dice que tiene código nativo | Firma el archivo antes de publicarlo con ReadyToRun. |
| No puede guardar para todo el equipo | Abre la consola como administrador, o usa `--scope user`. |
| Es otra cosa | Escribe `croket-snk --support` para abrir la página donde contarlo. |

# Desinstalar

```
dotnet tool uninstall --global CroketWorld.Snk
```

Las claves guardadas no se borran. En Linux están en `~/.local/share/croket-snk`.
