# 专注锁

[Windows 版 · 自律助手](WIN/) 只关闭 B 站首页标签。下方介绍 Android 版。

Android 9 及以上的离线自律工具。开启无障碍服务后，命中规则时先回到桌面，再请求系统锁屏。应用可能继续在后台运行，最近任务列表里也可能保留它的卡片。

<img src="docs/preview.png" alt="专注锁首页，守护中，四条规则已选" width="300">

## 安装与启用

1. 用手机下载 [专注锁 v1.0 安装包](https://github.com/thetlitiom/thetlitiom-s-ideas/releases/download/focus-lock-v1.0/FocusLock.apk) 并安装。也可以自行构建后，将 `build/FocusLock.apk` 复制到手机安装。
2. 打开「专注锁」→「开启无障碍服务」→「前往设置」。在系统无障碍列表或「已下载的应用」里找到「专注锁」，阅读并确认授权。
3. 返回首页，确认显示「专注守护中」。四条规则默认全选，可逐条关闭，也可以点「暂停拦截」。要撤销授权，在系统无障碍设置中关闭「专注锁」。

如果系统提示设置受限，请先核对安装包来源。仅在信任此应用时，按 [Android 受限制的设置说明](https://support.google.com/android/answer/12623953?hl=zh-hans) 在应用信息页操作。系统版本和厂商可能影响菜单位置。

## 识别范围

| 规则 | 触发条件 |
| --- | --- |
| 哔哩哔哩 | B 站主应用及已列出的变体进入前台 |
| 浏览器 | 系统登记的通用网页处理应用以及常见浏览器进入前台，放行 Chrome 正式版、Beta、Dev、Canary |
| 番茄免费小说 | `com.dragon.read` 进入前台 |
| QQ · 空友爱看 | QQ 中识别到该页标题、选中标签或空间内的入口点击时，先尝试返回上一级 |

浏览器按应用区分，不检查网址。可在首页查看系统识别出的浏览器。仅能打开特定域名的应用、其他应用里的网页和未向系统登记且不在内置名单里的浏览器可能不触发。打开可处理任意网页的第三方工具也可能触发。

QQ 依赖无障碍节点提供的页面文字和状态。普通聊天出现同名文字或仅展示未选中的标签，通常不会触发。不同 QQ 版本、界面语言及自绘控件可能造成漏判或误判。若发生误锁，可先关闭这一条，其他规则仍然有效。

无障碍服务具备读取窗口内容和执行全局操作的能力。本应用核对前台应用包名，仅对启用的 QQ 规则检查相关页面标记。设置保存在本机，应用不保存页面内容、不申请网络权限。锁屏调用 [Android 无障碍服务的全局操作](https://developer.android.com/reference/android/accessibilityservice/AccessibilityService#GLOBAL_ACTION_LOCK_SCREEN)，解锁方式沿用手机设置。

## 构建和测试

使用 PowerShell 7、JDK 21、Android SDK Platform 35 和 Build Tools 35.0.0。设置 `ANDROID_HOME`，或给构建脚本传入 `-Sdk`。也可以通过 `-Tools` 和 `-Platform` 分别指定构建工具与平台目录。

```powershell
./test.ps1
./build.ps1
```

测试脚本仅需 JDK。构建脚本生成并校验 `build/FocusLock.apk`。首次构建会在 `.local` 生成签名文件 `signing.p12` 和密码文件 `signing.local`。请一起私密备份，以便后续覆盖安装。不要将它们提交到仓库。

### 验证记录

- JVM 测试覆盖包名优先级、Chrome 例外、QQ 文字和页面状态判定。
- Android 15 模拟器上已用模拟包名、浏览器声明和 QQ 测试页面验证锁屏、解锁回桌面、规则开关、暂停恢复以及新安装浏览器识别。测试未使用真实的第三方客户端。
- 真机验收时，先用 Chrome 和 QQ 聊天确认可以正常使用，再分别打开 B 站、其他浏览器、番茄免费小说和 QQ 空间的「空友爱看」。每次锁屏后解锁，检查是否已回到桌面。
