# 视频寻找酱 · Videos Finder

在 Windows 上按关键词搜索 B 站视频，再查找视频里的弹幕和评论。可以按匹配数排序，点击一条弹幕回到对应的分 P 和播放时间。

[下载安装向导](https://github.com/thetlitiom/thetlitiom-s-ideas/releases/download/videos-finder-v1.3.0/VideosFinder-Setup.exe) · [v1.3.0 发布页](https://github.com/thetlitiom/thetlitiom-s-ideas/releases/tag/videos-finder-v1.3.0) · [使用说明](docs/使用说明.txt) · [离线源码包](https://github.com/thetlitiom/thetlitiom-s-ideas/releases/download/videos-finder-v1.3.0/VideosFinder-1.3.0-source.zip)

![视频寻找酱主窗口，左侧设置检索条件，右侧查看弹幕、评论匹配数及视频列表](docs/main.png)

## 快速上手

适用于 Windows 10 / 11 x64 和 .NET Framework 4.8。登录功能需要 Microsoft Edge WebView2 运行时。运行 **VideosFinder-Setup.exe**，安装向导默认使用 **D:\视频寻找酱**，可自行更改目录。安装包未签名，发布页提供 SHA-256 校验值。

1. 在「视频关键词」中填写主题、BV 号或完整视频链接。多个主题用逗号或换行分隔，结果按 BV 号去重。
2. 输入「弹幕关键词」。例如搜“木星”时填“引力，地球”，可找到提及任一词的弹幕。评论关键词留空会沿用弹幕关键词，也可以单独填写。
3. 设置扫描范围和「最小匹配数」。同一条内容出现多个词只算一条。最小匹配数为 5 时，3 条匹配弹幕和 2 条匹配评论就能让视频达标。
4. 开始检索。可按总匹配数、弹幕匹配数或评论匹配数从高到低排序，也能切回原扫描顺序。点击视频可以看明细、复制内容或打开原视频。

「命中视频」只显示达标视频，CSV 每行对应一条匹配内容。「扫描记录」包括未达标的视频，CSV 每行对应一个视频，并标出读取范围和异常。两种导出都保留列表排序。

## 范围与隐私

- 每个视频词最多查询 50 页、1000 个候选视频。当前弹幕池和评论页可能只返回部分内容。评论匹配数包含随页面返回的楼中楼回复。游客可见的评论通常较少。没有命中仅代表本次读取的内容中没有找到匹配。
- 默认按第 1 P 检索弹幕。「每视频前几 P」填 0 可扫描所有分 P。请求逐个进行，遇到访问限制时会暂停。请遵守平台规则，尊重用户隐私。
- 视频搜索词和编号会发送给 B 站，弹幕、评论关键词在本机匹配。最近一次检索的进度、统计和命中原文保存在 %LOCALAPPDATA%\VideoFinderChan\LastSearch。可以暂停后续查，或点「清空记录」删除这些数据。已导出的 CSV 会保留。
- 默认使用临时登录。个人电脑上可在登录前勾选「记住登录状态」，由应用独立的 WebView2 配置文件保存会话。重启后会重新核验并显示昵称。「退出并忘记」可清除保存的登录。卸载前如需清理本地数据，请先退出并忘记，再清空记录。

## 构建与测试

在此项目目录打开 PowerShell 7。应用使用 Windows 自带的 .NET Framework C# 编译器，构建和离线测试无需下载依赖。

~~~powershell
.\build.ps1
.\test.ps1
~~~

主程序在 **build\bin\视频寻找酱.exe**。用于登录的 DLL 和第三方声明请与程序一起保留。测试默认离线运行，临时文件保存在 **build\test-output**。

| 命令 | 用途 |
| --- | --- |
| .\test.ps1 online | 联网检索两个公开视频并验证暂停、恢复和分类排序 |
| .\test.ps1 login | 测试登录窗口、超时处理和模拟登录响应 |
| .\test.ps1 portal | 检查内置浏览器的访客连接 |
| .\test.ps1 remember | 用两个进程测试登录状态保存、恢复和清除 |

如需重新制作安装包，安装 NSIS 3 Unicode 后运行下列命令。可通过 -MakeNSIS 指定 makensis.exe 的完整路径。

~~~powershell
.\build.ps1 -Installer
~~~

安装包输出到 **build\VideosFinder-Setup.exe**。发布页另附独立源码压缩包，解压后按其中的「构建说明.txt」操作。

[WebView2 SDK 1.0.3537.50](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.3537.50) 所需的三个 Microsoft 组件位于 [third_party/WebView2](third_party/WebView2/)，附带 [许可](third_party/WebView2/LICENSE.txt) 和 [第三方声明](third_party/WebView2/NOTICE.txt)。
