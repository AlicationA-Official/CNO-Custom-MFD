# Building CNO Custom MFD

## Prerequisites

- A local Windows installation of *Nuclear Option* with **BepInEx 5** and **CNO‑EVIL 1.1.7.1** installed.
- A **.NET SDK** with the Roslyn C# compiler. Run `dotnet --list-sdks` to check that an SDK is available.
- **BepInEx ConfigurationManager** for using the F1 menu in-game. The build itself requires only the game, BepInEx, and CNO‑EVIL assemblies.

## Build

Open PowerShell in this folder and replace the example path with your own game installation folder.

```powershell
.\Build.ps1 -GameDir 'X:\SteamLibrary\steamapps\common\Nuclear Option'
```

The script reads dependencies from your game installation and writes `out/CnoCustomMfd.dll`. You can choose another output folder with `-OutputDir`.

The script looks for `CNOEVIL.dll` in `BepInEx/plugins` and its subfolders. If there are multiple copies or the DLL is stored elsewhere, pass the path of the **1.1.7.1** DLL with `-CnoDllPath`.

To test the build, copy the generated DLL into the game's `BepInEx/plugins` folder and launch the game. Open **F1 → CNO自定义MFD / CNO Custom MFD**.

---

# 编译 CNO自定义MFD

## 编译环境

- Windows 上已安装《Nuclear Option》，并装有 **BepInEx 5** 和 **CNO‑EVIL 1.1.7.1**。
- 带 Roslyn C# 编译器的 **.NET SDK**。可运行 `dotnet --list-sdks` 检查是否已安装 SDK。
- 在游戏里使用 F1 菜单需要 **BepInEx ConfigurationManager**。编译只需要读取游戏、BepInEx 和 CNO‑EVIL 的程序集。

## 编译步骤

在此文件夹中打开 PowerShell，把示例路径换成你自己的游戏安装目录。

```powershell
.\Build.ps1 -GameDir 'X:\SteamLibrary\steamapps\common\Nuclear Option'
```

脚本会读取游戏安装目录中的依赖，并生成 `out/CnoCustomMfd.dll`。可用 `-OutputDir` 指定其他输出目录。

脚本会在 `BepInEx/plugins` 及其子目录中查找 `CNOEVIL.dll`。如果存在多份 DLL，或 DLL 存放在其他位置，可用 `-CnoDllPath` 指定 **1.1.7.1** 版本的 DLL 路径。

要测试编译结果，把生成的 DLL 复制到游戏的 `BepInEx/plugins` 文件夹，启动游戏后打开 **F1 → CNO自定义MFD / CNO Custom MFD**。
