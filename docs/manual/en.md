---
title: Croket.Snk
subtitle: User manual · version 0.0.1
lang: en-GB
---

# What it does

`croket-snk` signs .NET assemblies, that is, `.dll` and `.exe` files, with a **strong name**. A strong name identifies the assembly with a key. Some programs and libraries need it before they can use the assembly.

The program works with the compiled file, so you do not need its project. It also creates the key, stores it and checks signatures.

A strong name does not prove that a file can be trusted. That needs a signature with a certificate, which is a different thing.

# Download

The [downloads](https://github.com/croketworld/Croket.Snk/releases/latest) page has one file for Windows and one for Linux, both 64-bit (x64). There is nothing to install and they do not need .NET.

On Windows, extract the `.zip` file to a folder and open a console in it. Keep `croket-snk.exe` with the other files, because it needs them. Windows may warn that it does not know the publisher, because the program is not digitally signed.

On Linux, open a console where the download is and type:

```
tar -xzf Croket.Snk-*-linux-x64.tar.gz
cd Croket.Snk-*-linux-x64
```

The examples in this manual use `croket-snk`. From the program's folder, type `.\croket-snk` on Windows or `./croket-snk` on Linux. To check that it works, add `--version`.

## Install from the source code

This lets you type `croket-snk` in any folder. You need the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0) and [Git](https://git-scm.com/downloads). Open a console and type:

```
git clone https://github.com/croketworld/Croket.Snk.git
cd Croket.Snk
dotnet pack Croket.Snk --configuration Release --output package
dotnet tool install --global CroketWorld.Snk --add-source ./package
```
# Sign with the menu

Type `croket-snk` and press Enter.

![croket-snk menu](../images/menu-en.png)

1. Choose **2** to see what the program would do, without changing anything.
2. Type the path of the assembly. You can also drag the file to the console.
3. If you already have a key, type the path of its `.snk` file. If not, press Enter: the program creates one.
4. If everything is right, choose **3** and repeat the details to sign.

On Linux and macOS the program also asks for a password, to store the key encrypted. If you leave it empty, the key is not stored and only the `.snk` file remains.

# Sign with commands

![Signing and checking an assembly](../images/console-en.png)

The key is stored for the whole computer, and that needs a console opened as administrator. If you would rather store it only for you, add `--scope user`. The menu always stores it only for you.

| I want to… | I type… |
| --- | --- |
| Show an assembly and check its signature | `croket-snk --verify MyLibrary.dll` |
| See what it would do, without changes | `croket-snk MyLibrary.dll --sign --dry-run` |
| Sign | `croket-snk MyLibrary.dll --sign` |
| Sign several at once | `croket-snk One.dll Two.dll --sign --key MyKey.snk` |
| Sign with my key | `croket-snk MyLibrary.dll --sign --key MyKey.snk` |
| Only create the key | `croket-snk MyLibrary.dll` |
| Not leave a `.snk` file | `croket-snk MyLibrary.dll --sign --store-only` |
| Use it from another program | `croket-snk MyLibrary.dll --sign --json` |

## Understand the result

| Line | What it says |
| --- | --- |
| state | How the assembly was before starting. |
| key | Key file, and whether it has just been created. |
| container | Name used to store the key. |
| signature | Whether it has been signed, and the **token**, which is the short identity of the key. |
| copy | Copy of the original assembly. |
| valid | Whether the content is exactly what was signed. |

# Take care of your keys

- **Make a copy of the key.** If you lose it, you will not be able to publish new versions with the same identity.
- **Do not publish the `.snk` file.** It contains the private key without encryption, because that format does not allow it.
- **Windows** keeps the key in the system's key store.
- **Linux and macOS** keep it encrypted with your password. Use `--ask-password` to type it. In automatic processes you can use the `CROKET_SNK_PASSWORD` variable. If you forget the password, it cannot be recovered.

## Change the key

The program does not replace a key or change the identity of an assembly without your permission:

| Option | What it allows |
| --- | --- |
| `--force-rekey` | Sign an assembly that already has another key. |
| `--force-key` | Create a new key even if there is a file. The previous one is kept as `.bak`. |
| `--force-register` | Replace the key stored with that name. On Windows the previous one is lost: save its `.snk` first. |

If you change the key of a library, the programs that use it will not find it until you compile them again.

# Go back

When you sign, the original stays next to the assembly, ending in `.bak`. To recover it, delete the signed file and remove `.bak` from the name of the copy. If there is a `.pdb.bak` file, do the same with it.

# If something goes wrong

| What happens | What you can do |
| --- | --- |
| The console does not find `croket-snk` | Close the console and open another one. |
| "The assembly already has another key" | Use the original key with `--key`, or accept the change with `--force-rekey`. |
| "Already has another key" in the container | Choose another name with `--container`. |
| "Is stored with a password" | Add `--ask-password`. |
| It says that it has native code | Sign the file before publishing it with ReadyToRun. |
| It cannot store it for the whole computer | Open the console as administrator, or use `--scope user`. |
| It is something else | Type `croket-snk --support` to open the page where you can report it. |

# Uninstall

```
dotnet tool uninstall --global CroketWorld.Snk
```

The stored keys are not deleted. On Linux they are in `~/.local/share/croket-snk`.
