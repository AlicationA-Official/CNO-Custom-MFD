# CNO Custom MFD

**CNO Custom MFD** is a **CNO‑EVIL** add-on for *Nuclear Option*. It lets you control the PortalMFD cockpit overlay per aircraft and display CNO pages in separate, movable windows.

If a modded aircraft has custom instruments or an unusually shaped MFD that makes the PortalMFD overlay look misaligned, select **Keep Aircraft** for that aircraft type. You can keep its cockpit instruments and still view CNO’s tactical display, radar, or radar warnings in separate windows.

- **Per-aircraft cockpit settings.** Keep the aircraft’s own instruments, enable the PortalMFD overlay, or follow your CNO‑EVIL settings. Your choice is saved for each aircraft type.
- **Up to seven independent windows.** Assign each window a page from **TSD, RADAR, RWR, EOTS, SMS, NAV, and HSI**, or turn it off individually.
- **Adjustable window layout.** Drag windows around the F1 layout preview and resize them from the bottom-right corner, or enter exact position and size percentages. The layout is shared across aircraft. You can also adjust opacity and bind a shortcut to show or hide the windows.
- **Optional third-person display.** Enable **Show windows in third person** under **Floating Windows** to see them in chase, orbit, and flyby views of your aircraft. This option is off by default.
- **English and Simplified Chinese.** Choose **Auto**, **简体中文**, or **English** under **Language / 菜单语言** in the F1 menu. Auto follows your system display language. The language preference is saved separately, so your existing aircraft settings, page selections, and window layout carry over when you switch.

## Unity 6 compatibility

This version targets **CNO‑EVIL 1.1.7.1** on Unity 6. CNO now offers five cockpit pages. This add-on supplies **SMS** and **HSI** as independent floating instruments so you can keep using all seven window selections. SMS shows stores and ammunition by hardpoint. HSI shows heading, track, flight data and the bearing and distance to the nearest friendly airbase with a runway.

## Installation and setup

Install **BepInEx 5**, **CNO‑EVIL 1.1.7.1** and **BepInEx ConfigurationManager**. Place `CnoCustomMfd.dll` in the game’s `BepInEx/plugins` folder. If you’re upgrading, replace the DLL and keep your existing `BepInEx/config/com.cnocustommfd.nuclearoption.cfg`. In-game, open **F1 → CNO自定义MFD / CNO Custom MFD** and select a page under **Window 1** to enable your first window.

---

# CNO自定义MFD

**CNO自定义MFD** 是《Nuclear Option》的 **CNO‑EVIL** 附属模组。它让你按机型决定是否启用 PortalMFD 座舱覆盖，也可以把需要的 CNO 页面独立放到屏幕上。

如果一架模组飞机自带专用 MFD，或者异形屏幕套用 PortalMFD 后出现画面错位，可以为这架飞机选择 **保留原机**。这样既能使用原机的座舱仪表，也能在屏幕边上查看 CNO 的战术态势、雷达或告警页面。

- **按机型设置座舱模式。** 可保留原机仪表、启用 PortalMFD 覆盖，或跟随 CNO‑EVIL 的设置。每种机型单独保存。
- **最多七个独立浮窗。** 每个窗口可选择 **TSD 战术态势、RADAR 雷达、RWR 雷达告警、EOTS 光电画面、SMS 挂载管理、NAV 导航地图、HSI 水平态势仪**，也可以单独关闭。
- **自由调整浮窗布局。** 在 F1 的布局预览里拖动窗口位置，拉右下角调整大小，也可以直接输入位置和尺寸百分比。浮窗布局在各机型间共用，支持调整透明度和绑定显隐快捷键。
- **可选的第三人称浮窗。** 在「浮窗」里开启「第三人称显示浮窗」，即可在追尾、环绕和掠过视角中查看本机浮窗。此选项默认关闭。
- **中英文切换。** 在 F1 的 **菜单语言 / Language** 中可选择 **自动、简体中文或 English**。自动模式跟随系统界面语言。语言偏好单独保存，切换语言后原有的机型设置、浮窗页面和布局都会保留。

## Unity 6 适配

此版本适配 Unity 6 版游戏和 **CNO‑EVIL 1.1.7.1**。新版 CNO 座舱提供五种页面，本附属模组另外提供 **SMS** 和 **HSI** 独立浮窗，原来的七种浮窗选项均可使用。SMS 按挂点显示武器和弹量，HSI 显示航向、航迹、飞行数据，以及最近带跑道的友方机场的方位和距离。

## 安装与使用

安装 **BepInEx 5**、**CNO‑EVIL 1.1.7.1** 和 **BepInEx ConfigurationManager**。将 `CnoCustomMfd.dll` 放入游戏的 `BepInEx/plugins` 文件夹。旧版用户直接替换 DLL，保留原有的 `BepInEx/config/com.cnocustommfd.nuclearoption.cfg`。进入游戏后打开 **F1 → CNO自定义MFD / CNO Custom MFD**，在「窗口 1」选择页面即可启用第一个浮窗。