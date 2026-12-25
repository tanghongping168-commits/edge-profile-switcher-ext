# Edge Profile Switcher · Microsoft Edge 多账号独立窗口隔离切换扩展

![License: All Rights Reserved](https://img.shields.io/badge/License-All%20Rights%20Reserved%20(Non--Open--Source)-d93025.svg) ![Edge MV3](https://img.shields.io/badge/Edge-Manifest%20V3-0078D7?logo=microsoftedge) ![C#](https://img.shields.io/badge/Native%20Host-.NET%20C%23-512BD4) ![Windows](https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D6)

## 一、项目定位与核心痛点

同时运营或测试多个平台账号时，频繁退出/登录极其繁琐，而无痕模式关闭即丢失会话；普通多浏览器 Profile 切换也缺乏针对特定工作台的轻量备注与一键直达入口。

我编写了这个轻量级 **Edge MV3 扩展 + Windows 本地宿主（Native Messaging）** 组合工具，实现「每个账号一个独立 Edge 窗口与隔离数据目录，多账号同时在线、备注直达、零网站数据读取权限」。

## 二、核心功能与技术亮点

- **真隔离多账号并发在线**：为每个新增账号创建独立的 Edge User Data 目录与窗口，登录态互不干扰，关闭后下次仍可直接恢复。
- **最小权限安全设计**：扩展仅申请 `nativeMessaging` 权限，无需任何 `<all_urls>` 或读取网页/Cookie 权限，账号备注与浏览器数据完全保留在本机。
- **免安装运行时依赖**：`install.cmd` / `install.ps1` 直接调用 Windows 自带的 .NET Framework 编译 C# 宿主程序 `WorkBuddyEdgeHost.exe` 并完成当前用户级注册表登记。
- **一键安装与无损卸载**：卸载脚本仅移除 Native Messaging 注册与宿主程序，安全保留已保存的本地账号数据以防误删。

## 三、系统架构与实现思路

```text
Edge Toolbar Popup (Manifest V3, popup.html / popup.js)
        │  chrome.runtime.sendNativeMessage (only nativeMessaging permission)
        ▼
Windows Native Messaging Host (host/, C# compiled via built-in csc.exe)
        │  reads/writes %LOCALAPPDATA%\WorkBuddyEdgeSwitcher
        ▼
Isolated Microsoft Edge Processes (--user-data-dir per account)
```

## 四、本地运行与安装

**环境要求**：Windows 10/11、Microsoft Edge。

1. 双击根目录 `install.cmd` 自动编译并注册本地助手。
2. 打开 `edge://extensions`，开启「开发人员模式」。
3. 点击「加载解压缩的扩展」，选择当前项目根目录（包含 `manifest.json` 的目录）。
4. 从工具栏固定扩展图标，点击「添加账号」输入备注即可创建独立会话窗口。

卸载：在 `edge://extensions` 移除扩展后，双击 `uninstall.cmd`。

## 五、效果展示

> *待补充界面截图（推荐补充：工具栏多账号弹窗界面、双账号独立窗口并行在线截图）。*

<!-- ![扩展弹窗](docs/screenshots/popup.png) -->

---

## 版权与非开源声明（All Rights Reserved）

**Copyright © 2026 tanghongping168-commits. All Rights Reserved.**

本项目源码仅供**公开展示与个人作品集浏览**，**不构成任何形式的开源授权**。

- 未经作者书面授权，严禁任何个人或组织以任何形式对本项目代码、设计文档、规则资产及衍生内容进行复制、修改、商用、集成、外包交付或二次分发。
- 详情请参阅根目录 [`LICENSE`](LICENSE) 文件。
- 如需商业使用、技术交流或定制授权，请通过 GitHub 主页联系作者获取书面许可。
