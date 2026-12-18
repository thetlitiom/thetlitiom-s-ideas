# 自律助手 · Windows

只关闭当前浏览器里的 B 站首页标签，保留视频、搜索、动态等页面。不会锁屏。拦截和登录自启可分别开关。

[下载安装向导](https://github.com/thetlitiom/thetlitiom-s-ideas/releases/download/focus-lock-win-v1.0/FocusLock-Setup.exe) · [版本和校验值](https://github.com/thetlitiom/thetlitiom-s-ideas/releases/tag/focus-lock-win-v1.0) · [Android 版](../)

<img src="docs/dashboard.png" alt="自律助手的首页拦截和登录自启开关" width="440">

## 安装和使用

适用于配有 D 盘和 .NET Framework 4.8 的 Windows 10 / 11 x64 桌面。安装向导未使用代码签名证书，下载后可按发布页提供的 SHA-256 校验。

1. 将 `FocusLock-Setup.exe` 下载到非系统盘，运行后选择是否登录自启，点击「开始安装」。向导固定安装到 `D:\自律助手`，遇到已有文件会停止。
2. 点击「启动自律助手」。点击右上角关闭按钮可收起到托盘。左键单击托盘月亮图标或再次运行程序可打开主界面。
3. 右键单击托盘图标可以暂停、恢复或退出。暂停状态会保留到下次运行。要停止每次登录时运行，请单独关闭「登录自启」。
4. 卸载时先在托盘中选择「退出程序」，再运行**同一份安装向导**并确认卸载。向导会核对程序文件，只清理自身文件和启动项，保留目录里的其他资料。

<details>
<summary>查看安装向导</summary>

<img src="docs/setup.png" alt="安装向导的 D 盘安装位置和自启选项" width="440">

</details>

## 拦截规则

| 当前地址 | 行为 |
| --- | --- |
| `bilibili.com/`、`www.bilibili.com/`、`m.bilibili.com/` | 关闭当前首页标签，包括带常规查询参数的首页 |
| `www.bilibili.com/video/…`、`m.bilibili.com/video/…` | 放行视频 |
| `search.bilibili.com`、`t.bilibili.com`、`space.bilibili.com`、`live.bilibili.com` | 放行搜索、动态、个人空间和直播 |
| 地址栏正在编辑、窗口不在前台、网址无法确认 | 暂不操作 |

程序通过 Windows UI Automation 读取前台浏览器地址栏，连续确认后优先调用选中标签的关闭按钮。浏览器没有公开按钮时，会再次检查焦点和地址后尝试 `Ctrl+W`。如果这是窗口的最后一个标签，浏览器可能随之关闭空窗口。程序不会强制结束浏览器进程。

适配目标包括 Chrome、Edge、Firefox 等浏览器的常见中文和英文界面。全屏隐藏地址栏、浏览器版本或语言差异、特殊窗口、权限差异都可能影响识别。后台标签切到前台后才检查。仅靠页面标题不会触发拦截。

## 文件和隐私

安装目录中只有 `自律助手.exe` 与 `设置.ini`。程序不联网、不记录浏览历史，拦截次数只保留在当前进程中。应用不向 C 盘安装文件，不创建桌面快捷方式，也不使用 AppData 存放设置或日志。

登录自启使用当前用户的 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` 下的 `Thetlitiom.FocusLock` 值。关闭自启时移除该值。Windows 自行管理的注册表、预读取和安全记录仍可能使用系统盘。

## 从源码构建

在非 C 盘检出仓库，用 64 位 PowerShell 进入本目录，执行以下命令。

```powershell
./build.ps1 -Test
```

构建使用系统 .NET Framework 编译器，生成 `build/FocusLock-Setup.exe`。临时文件和预览图位于 `build/temp/`。不需要 Visual Studio、浏览器扩展或第三方安装器。部署到空目录可使用向导的 `--install` 参数，会默认启用登录自启。

测试覆盖地址规则、窗口切换、配置保存、安装与卸载，并使用 WinForms、WPF 测试窗口验证 UI Automation 的地址读取、标签关闭与保留其他标签。测试不发送真实关闭快捷键，不等同于各浏览器版本的实测。
