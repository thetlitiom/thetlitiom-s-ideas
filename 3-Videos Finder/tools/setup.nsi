Unicode true
!include "MUI2.nsh"
!include "x64.nsh"
Name "视频寻找酱"
OutFile "..\build\VideosFinder-Setup.exe"
InstallDir "D:\视频寻找酱"
RequestExecutionLevel user
SetCompressor /SOLID lzma
BrandingText "视频寻找酱  1.3.0"
VIProductVersion "1.3.0.0"
VIAddVersionKey "ProductName" "视频寻找酱"
VIAddVersionKey "FileDescription" "视频寻找酱 安装向导"
VIAddVersionKey "LegalCopyright" "视频寻找酱"
VIAddVersionKey "FileVersion" "1.3.0"
!define MUI_ICON "..\build\app.ico"
!define MUI_UNICON "..\build\app.ico"
!define MUI_WELCOMEFINISHPAGE_BITMAP "..\build\wizard.bmp"
!define MUI_UNWELCOMEFINISHPAGE_BITMAP "..\build\wizard.bmp"
!define MUI_WELCOMEPAGE_TITLE "欢迎安装视频寻找酱"
!define MUI_WELCOMEPAGE_TEXT "按视频关键词、BV 号或链接查找 B 站视频，再筛选弹幕和评论。$\r$\n$\r$\n安装前请关闭已打开的视频寻找酱。程序为当前 Windows 用户安装，默认目录为 D:\视频寻找酱。$\r$\n$\r$\n点击「下一步」选择安装位置。"
!define MUI_ABORTWARNING
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\视频寻找酱.exe"
!define MUI_FINISHPAGE_RUN_TEXT "启动视频寻找酱"
!define MUI_FINISHPAGE_SHOWREADME "$INSTDIR\使用说明.txt"
!define MUI_FINISHPAGE_SHOWREADME_TEXT "查看使用说明"
!define MUI_FINISHPAGE_SHOWREADME_NOTCHECKED
!insertmacro MUI_PAGE_FINISH
!define MUI_UNCONFIRMPAGE_TEXT_TOP "如曾记住登录，请先在应用中点「退出并忘记」，再关闭程序。卸载会保留本地应用数据和已导出的文件。"
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_UNPAGE_FINISH
!insertmacro MUI_LANGUAGE "SimpChinese"
!define UNKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\VideoFinderChan"
Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_OK "此版本需要 64 位 Windows。"
    Abort
  ${EndIf}
  IfFileExists "D:\*.*" +2 0
  StrCpy $INSTDIR "$LOCALAPPDATA\Programs\视频寻找酱"
FunctionEnd
Section "视频寻找酱（必选）" Main
 SectionIn RO
 SetShellVarContext current
 SetOutPath "$INSTDIR"
 File "..\build\bin\视频寻找酱.exe"
 File "..\build\bin\Microsoft.Web.WebView2.Core.dll"
 File "..\build\bin\Microsoft.Web.WebView2.Wpf.dll"
 File "..\build\bin\WebView2Loader.dll"
 File "..\build\bin\WebView2-LICENSE.txt"
 File "..\build\bin\WebView2-NOTICE.txt"
 File "..\docs\使用说明.txt"
 WriteUninstaller "$INSTDIR\卸载视频寻找酱.exe"
 WriteRegStr HKCU "${UNKEY}" "DisplayName" "视频寻找酱"
 WriteRegStr HKCU "${UNKEY}" "DisplayVersion" "1.3.0"
 WriteRegStr HKCU "${UNKEY}" "DisplayIcon" "$INSTDIR\视频寻找酱.exe"
 WriteRegStr HKCU "${UNKEY}" "InstallLocation" "$INSTDIR"
 WriteRegStr HKCU "${UNKEY}" "UninstallString" '"$INSTDIR\卸载视频寻找酱.exe"'
 WriteRegDWORD HKCU "${UNKEY}" "NoModify" 1
 WriteRegDWORD HKCU "${UNKEY}" "NoRepair" 1
 CreateDirectory "$SMPROGRAMS\视频寻找酱"
 CreateShortcut "$SMPROGRAMS\视频寻找酱\视频寻找酱.lnk" "$INSTDIR\视频寻找酱.exe"
 CreateShortcut "$SMPROGRAMS\视频寻找酱\使用说明.lnk" "$INSTDIR\使用说明.txt"
 CreateShortcut "$SMPROGRAMS\视频寻找酱\卸载视频寻找酱.lnk" "$INSTDIR\卸载视频寻找酱.exe"
SectionEnd
Section "创建桌面快捷方式" Desk
 CreateShortcut "$DESKTOP\视频寻找酱.lnk" "$INSTDIR\视频寻找酱.exe"
SectionEnd
!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
 !insertmacro MUI_DESCRIPTION_TEXT ${Main} "安装程序、登录组件、使用说明以及开始菜单快捷方式。登录为可选功能。"
 !insertmacro MUI_DESCRIPTION_TEXT ${Desk} "在当前用户的桌面添加视频寻找酱快捷方式。"
!insertmacro MUI_FUNCTION_DESCRIPTION_END
Section "Uninstall"
 SetShellVarContext current
 Delete "$INSTDIR\视频寻找酱.exe"
 Delete "$INSTDIR\Microsoft.Web.WebView2.Core.dll"
 Delete "$INSTDIR\Microsoft.Web.WebView2.Wpf.dll"
 Delete "$INSTDIR\WebView2Loader.dll"
 Delete "$INSTDIR\WebView2-LICENSE.txt"
 Delete "$INSTDIR\WebView2-NOTICE.txt"
 Delete "$INSTDIR\使用说明.txt"
 Delete "$INSTDIR\卸载视频寻找酱.exe"
 Delete "$SMPROGRAMS\视频寻找酱\视频寻找酱.lnk"
 Delete "$SMPROGRAMS\视频寻找酱\使用说明.lnk"
 Delete "$SMPROGRAMS\视频寻找酱\卸载视频寻找酱.lnk"
 RMDir "$SMPROGRAMS\视频寻找酱"
 Delete "$DESKTOP\视频寻找酱.lnk"
 DeleteRegKey HKCU "${UNKEY}"
 RMDir "$INSTDIR"
SectionEnd
