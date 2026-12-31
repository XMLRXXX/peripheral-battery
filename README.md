# 外设电量

Windows 系统托盘小工具：实时查看键盘、鼠标和蓝牙耳机的电量，单文件绿色运行，启动后只驻留托盘，不弹窗、不占任务栏。

![面板预览](assets/panel-preview.png)

## 功能

- 托盘图标直接显示三台设备中的最低电量百分比
- 左键单击托盘图标展开紧凑电量面板，点击空白或按 Esc 自动隐藏
- 支持 **15 秒 / 1 分 / 3 分 / 5 分** 自动刷新间隔，设置自动保存
- 面板和右键菜单均可切换「开机自启动」
- 键盘、鼠标同时支持 2.4G 接收器和 USB 有线连接，自动识别并显示当前链路
- 蓝牙耳机读取 Windows 系统 HFP 电量上报
- 支持 `--dump` 命令行导出一次读数，方便排查

![图标预览](assets/icon-preview.png)

## 支持设备

| 设备 | 连接方式 | 读取内容 |
| --- | --- | --- |
| ATK V75X 键盘 | 2.4G 接收器 / USB 有线 | 电量、充电状态 |
| MAD 8K 鼠标 | 2.4G 接收器 / USB 有线 | 电量、充电状态、电压 |
| EDIFIER W860NB Pro 耳机 | 蓝牙 HFP | 电量 |

> 耳机使用 3.5mm 模拟音频线时不传输电量，面板会显示 `--`；切回蓝牙连接后会自动恢复读取。其他支持 Windows HFP 电量上报的蓝牙耳机也可自动识别。

## 使用

1. [直接下载最新版压缩包](https://github.com/XMLRXXX/peripheral-battery/releases/latest/download/PeripheralBattery-v1.0.0.zip)（或前往 [Releases 页面](https://github.com/XMLRXXX/peripheral-battery/releases/latest) 下载独立 exe / 图标），下载后解压并用 [SHA256SUMS.txt](https://github.com/XMLRXXX/peripheral-battery/releases/latest/download/SHA256SUMS.txt) 校验完整性。
2. 双击 `外设电量.exe` 运行，程序只出现在系统托盘。
3. 左键单击托盘图标打开面板；右键菜单可立即刷新、切换刷新间隔、开关开机自启动或退出。
4. Windows 11 首次使用：点击任务栏右下角 `^`，把托盘图标拖到任务栏上固定显示。

更多说明见 [docs/使用说明.txt](docs/使用说明.txt)。

### 可选配置

- 自动刷新间隔：`HKCU\Software\PeripheralBattery` 下的 DWORD 值 `RefreshSeconds`（`15 / 60 / 180 / 300`）
- 指定蓝牙耳机地址：同一位置新建字符串值 `HeadsetAddress`，填写不带冒号或横线的蓝牙地址；不填时自动识别 HFP/EDIFIER 设备
- 开机自启动：`HKCU\Software\Microsoft\Windows\CurrentVersion\Run` 下的 `PeripheralBattery`

## 构建

要求 Windows + .NET Framework 4.x（使用系统自带 `csc.exe`，无第三方依赖）。

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

输出位于 `dist/`：`外设电量.exe`、`外设电量.ico` 和 `使用说明.txt`。

## 目录结构

```text
peripheral-battery/
├─ src/PeripheralBattery.cs      # 主程序源码（C# 5 / WinForms）
├─ assets/                       # 应用图标、面板和图标预览图
├─ docs/使用说明.txt              # 使用说明
├─ build.ps1                     # 一键编译脚本
├─ LICENSE
└─ README.md
```

## 说明

- 键鼠电量通过厂商 HID 报文读取，仅针对上述已验证型号；其他型号可能需要自行适配报文格式。
- 耳机电量依赖 Windows 蓝牙 HFP 电量属性，需要系统已正确配对并连接耳机。
- 本项目与 ATK、MAD、EDIFIER 等品牌无关联，相关名称仅用于说明兼容设备。

## 免责声明

- 本工具仅为本机硬件状态读取与展示工具，电量数值依赖设备上报，仅供参考。
- 本项目与 ATK、MAD、EDIFIER 等品牌无关联，相关名称仅用于说明兼容设备；商标与品牌权利归各自所有者所有。

## License

[MIT](LICENSE)