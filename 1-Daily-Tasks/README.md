# Daily Tasks

**English** · [简体中文](#简体中文)

A native Android checklist for tasks you want to remember today. Set a due time and the app keeps reminding you until you check the task off or the day ends. Hourly tasks get one alert per occurrence.

**Android 8.0+** · **Java** · **Offline** · **No account required**

![Illustration of the daily checklist and an hourly schedule from 08:00 to 20:00](docs/preview.svg)

[Build and install](#build-and-install) · [Run the tests](#run-the-tests) · [Version history](CHANGELOG.md)

## Switch languages

Tap the sliders in the top right, then choose **English** or **简体中文** under **Language**. The app starts in English and remembers your selection. Dates, schedule labels, and reminders use the selected language. Your task titles, progress, and schedules stay as you entered them.

## Set up a reminder

1. Tap **Add task**, enter a name, and choose a due time.
2. Choose **Today only**, **Daily**, or **Custom**. For a custom schedule, review the next three occurrences and tap **Use schedule**.
3. Save the task and allow notifications. Open **Settings** and tap **Send test reminder** to check delivery.

Tap a task title to change its schedule. The progress bar counts tasks due today. Future tasks appear under **Upcoming**.

## Custom schedules

| Mode | Example | How it works |
| --- | --- | --- |
| Hours | Stretch every 3 hours from 08:00 to 20:00 | The window includes 20:00 and restarts each morning. Turn off the window to continue overnight. |
| Days | Water the plants every 3 days | A start on the 1st gives you the 4th, 7th, and 10th next. |
| Weeks | Call home every other Sunday | Weeks start on Monday. You can choose multiple weekdays. |
| Months | Review expenses on the last day of each month | Pick dates, the last day, or both. Short months skip dates they lack. |
| Cycle | Train for 2 days, rest for 1 | Choose a 3-day cycle and select days 1 and 2. The start date is day 1. |
| Dates | Pack for three trips | Select individual dates across months. Tap a date again to remove it. |

Regular overdue reminders repeat every **3 minutes** by default. Change the interval in **Settings** or pause reminders there. Completing or missing a task leaves its future schedule intact.

For hourly tasks, checking the box completes only the current occurrence. If several alerts were missed, the app considers only the most recent occurrence.

## Build and install

Run the commands below from the `1-Daily-Tasks` directory. Use PowerShell 7 and JDK 21. Install Android SDK Platform 35 and Build Tools 35.0.0, then set `ANDROID_HOME` to your SDK directory. The build uses the SDK tools directly, without Gradle or third-party app libraries.

```powershell
sdkmanager "platforms;android-35" "build-tools;35.0.0"
./build.ps1
```

The script signs and verifies `build/DailyTasks.apk`. Copy that file to an Android device to install it, or use `adb install -r build/DailyTasks.apk` with USB debugging enabled.

You can pass `-Sdk` instead of setting `ANDROID_HOME`. For separately installed tools, use `-Tools` and `-Platform` to specify the directories containing `aapt2` and `android.jar`. To reuse those paths, save them as the `tools` and `platform` fields in a local `.local/sdk.json` file.

> [!IMPORTANT]
> The first build creates a private key in `.local/signing.p12` and its password in `.local/signing.local`. Keep both private and back them up together. Android requires the same signing key for in-place updates. A fresh build cannot replace an installation signed with another key. Uninstalling clears your local tasks.

## Run the tests

The scheduler runs on the JVM, so these checks need only PowerShell 7 and JDK 21 on your path.

```powershell
./test.ps1
```

[PlanTest](src/test/java/cn/jinribizuo/daily/PlanTest.java) checks deadlines, missed reminders, daylight saving transitions, recurrence rules, and labels in both languages. [Compare](src/test/java/cn/jinribizuo/daily/Compare.java) checks 10,000 seeded schedules against a day-by-day search. [GitHub Actions](../.github/workflows/android.yml) runs the tests and verifies a freshly signed APK.

## Privacy and delivery

Tasks and settings stay in the app’s private `SharedPreferences`. The app requests no internet access. Android can display task titles in notifications, so check your lock screen settings if your tasks are sensitive.

On Android 12 and later, **Allow exact alarms** opens the system permission screen. Without that permission, reminders use inexact alarms and may arrive late. Battery restrictions can also delay delivery. After a force stop, reopen Daily Tasks to schedule reminders again.

## Authorship

The project owner provided the following credit.

> Written entirely by **ChatGPT 6.3 Astra High**.

---

## 简体中文

[English](#daily-tasks) · **简体中文**

**今日必做** 是一款原生 Android 任务清单。为任务设好截止时间，到点还没完成，应用就会反复提醒，直到你打勾或当天结束。按小时重复的任务每轮只提醒一次。

**Android 8.0 及以上** · **Java** · **离线使用** · **无需账号**

[界面示意图](docs/preview.svg) · [构建与安装](#构建与安装) · [运行测试](#运行测试) · [版本记录](CHANGELOG.md)

### 切换语言

首次打开时，应用默认显示英文。点击首页右上角的调节图标，在 **Language** 下选择 **简体中文**，即可切换到中文。要切回英文，在「提醒设置」的「语言」下选择 **English**。

应用会记住你的选择。界面、日期、重复周期和提醒通知会随之切换，自己填写的任务名称、完成进度和提醒时间都会保留。

### 设置提醒

1. 点击「添加任务」，输入名称并选择截止时间。
2. 选择「仅今天」「每天」或「自定义」。如果选择自定义，先查看近期安排，再点「使用此周期」。
3. 保存任务并允许通知。打开「设置」，点击「发送测试提醒」，检查是否能收到通知。

点击任务名称即可编辑任务。首页进度只统计当天的任务，未来的任务可以在「接下来」中查看和修改。

### 自定义周期

| 模式 | 示例 | 设置方法 |
| --- | --- | --- |
| 小时 | 08:00 至 20:00 每 3 小时伸展一次 | 开启「限定每天的提醒时段」，每天提醒 5 次，包含 20:00。关闭时段限制后可跨夜连续计时。 |
| 按天 | 每 3 天浇一次花 | 从 1 日开始，接下来是 4 日、7 日、10 日。 |
| 按周 | 每隔一周的周日给家人打电话 | 设为每 2 周并勾选周日。每周从周一开始，可多选。 |
| 按月 | 每月最后一天记账 | 可选多个日期，也可同时选择「每月最后一天」。当月没有的日期会跳过。 |
| 循环 | 练两天，休一天 | 设为每轮 3 天，选择第 1、2 天。开始日期算第 1 天。 |
| 选日期 | 出发前一天整理行李 | 在日历上跨月选择多个日期，再点一次即可取消。 |

常规任务逾期后默认每 **3 分钟** 提醒一次。可以在「设置」中修改间隔或暂停提醒。打勾或漏做都不会改变后续安排。

小时任务打勾后只完成当前一轮。若错过多轮，应用只提醒最近一轮。

### 构建与安装

请在 `1-Daily-Tasks` 目录中运行下方命令。准备 PowerShell 7、JDK 21、Android SDK Platform 35 和 Build Tools 35.0.0，将 `ANDROID_HOME` 指向 SDK 目录。项目直接使用 Android SDK 工具构建，无需 Gradle 或第三方应用库。

```powershell
sdkmanager "platforms;android-35" "build-tools;35.0.0"
./build.ps1
```

脚本会生成并验证签名后的 `build/DailyTasks.apk`。把文件复制到手机上安装，或开启 USB 调试后运行 `adb install -r build/DailyTasks.apk`。

也可以用 `-Sdk` 参数指定 SDK 目录。如果工具和平台分开安装，用 `-Tools` 指定包含 `aapt2` 的目录，用 `-Platform` 指定包含 `android.jar` 的目录。要复用这两个路径，可以将它们分别保存在本机 `.local/sdk.json` 的 `tools` 和 `platform` 字段中。

> [!IMPORTANT]
> 首次构建会生成签名私钥 `.local/signing.p12` 和密码文件 `.local/signing.local`。请一起备份并妥善保管，切勿上传。只有使用同一签名才能覆盖安装。卸载应用会清空本地任务。

### 运行测试

测试只需要 PowerShell 7 和 JDK 21，确保命令行可以调用 `java` 和 `javac`。

```powershell
./test.ps1
```

[PlanTest](src/test/java/cn/jinribizuo/daily/PlanTest.java) 检查截止时间、错过的提醒、夏令时切换、重复规则和中英文文案。[Compare](src/test/java/cn/jinribizuo/daily/Compare.java) 使用固定随机种子生成 10,000 组日程，与逐日查找的结果对照。[GitHub Actions](../.github/workflows/android.yml) 会运行测试，并构建 APK、验证签名。

### 隐私与提醒权限

任务和设置保存在应用私有的 `SharedPreferences` 中，应用不申请联网权限。通知中会显示任务名称，如果内容敏感，请检查手机的锁屏通知设置。

在 Android 12 及以上版本中，点击「允许精确闹钟」可打开系统授权页面。未授权时，应用会使用非精确闹钟，提醒可能延迟。省电限制也可能影响提醒时间。手动强行停止应用后，需要重新打开应用才能恢复提醒。

### 项目署名

根据项目所有者提供的署名，本项目全部由 **ChatGPT 6.3 Astra High** 编写。
