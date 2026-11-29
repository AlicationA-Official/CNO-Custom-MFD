# CNO Custom MFD 1.1.0

**CNO Custom MFD** is a **CNO‑EVIL** add-on for *Nuclear Option*. It lets you control the PortalMFD cockpit overlay per aircraft and display CNO pages in separate, movable windows.

If a modded aircraft has custom instruments or an unusually shaped MFD that makes the PortalMFD overlay look misaligned, select **Keep Aircraft** for that aircraft type. You can keep its cockpit instruments and still view CNO’s tactical display, radar, or radar warnings in separate windows.

- **Per-aircraft cockpit settings.** Keep the aircraft’s own instruments, enable the PortalMFD overlay, or follow your CNO‑EVIL settings. Your choice is saved for each aircraft type.
- **Up to seven independent windows.** Assign each window a page from **TSD, RADAR, RWR, EOTS, SMS, NAV, and HSI**, or turn it off individually.
- **Adjustable window layout.** Drag windows around the F1 layout preview and resize them from the bottom-right corner, or enter exact position and size percentages. The layout is shared across aircraft. You can also adjust opacity and bind a shortcut to show or hide the windows.
- **New in 1.1.0 — English and Simplified Chinese.** Choose **Auto**, **简体中文**, or **English** under **Language / 菜单语言** in the F1 menu. Auto follows your system display language. The language preference is saved separately, so your existing aircraft settings, page selections, and window layout carry over when you switch.

## Installation and setup

Place `CnoCustomMfd.dll` in the game’s `BepInEx/plugins` folder. If you’re upgrading, replace the DLL and keep your existing configuration file. This release supports **CNO‑EVIL 1.1.6** and uses **BepInEx ConfigurationManager** for the F1 menu. In-game, open **F1 → CNO自定义MFD / CNO Custom MFD**.

## Building from source

See the [build instructions](BUILD.md) for the prerequisites and PowerShell command.

---

# CNO自定义MFD 1.1.0

**CNO自定义MFD** 是《Nuclear Option》的 **CNO‑EVIL** 附属模组。它让你按机型决定是否启用 PortalMFD 座舱覆盖，也可以把需要的 CNO 页面独立放到屏幕上。

如果一架模组飞机自带专用 MFD，或者异形屏幕套用 PortalMFD 后出现画面错位，可以为这架飞机选择 **保留原机**。这样既能使用原机的座舱仪表，也能在屏幕边上查看 CNO 的战术态势、雷达或告警页面。

- **按机型设置座舱模式。** 可保留原机仪表、启用 PortalMFD 覆盖，或跟随 CNO‑EVIL 的设置。每种机型单独保存。
- **最多七个独立浮窗。** 每个窗口可选择 **TSD 战术态势、RADAR 雷达、RWR 雷达告警、EOTS 光电画面、SMS 挂载管理、NAV 导航地图、HSI 水平态势仪**，也可以单独关闭。
- **自由调整浮窗布局。** 在 F1 的布局预览里拖动窗口位置，拉右下角调整大小，也可以直接输入位置和尺寸百分比。浮窗布局在各机型间共用，支持调整透明度和绑定显隐快捷键。
- **1.1.0 新增中英文切换。** 在 F1 的 **菜单语言 / Language** 中可选择 **自动、简体中文或 English**。自动模式跟随系统界面语言。语言偏好单独保存，切换语言后原有的机型设置、浮窗页面和布局都会保留。

## 安装与使用

将 `CnoCustomMfd.dll` 放入游戏的 `BepInEx/plugins` 文件夹。旧版用户直接替换 DLL，保留现有配置文件即可。此版本适配 **CNO‑EVIL 1.1.6**，F1 菜单由 **BepInEx ConfigurationManager** 提供。进入游戏后打开 **F1 → CNO自定义MFD / CNO Custom MFD**。

## 从源码编译

编译环境和 PowerShell 命令见[编译说明](BUILD.md#编译-cno自定义mfd)。
