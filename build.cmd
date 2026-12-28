@echo off
rem Builds dist\Othela.exe with the C# compiler that ships with Windows. Nothing to install.
setlocal
cd /d "%~dp0"
set NET=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
set CSC="%NET%\csc.exe" /nologo /codepage:65001 /optimize+ /r:System.Web.Extensions.dll /res:data\catalog.json,catalog.json /res:data\settings.json,settings.json /res:data\variety.json,variety.json
if not exist dist mkdir dist

%CSC% /out:"%TEMP%\othela-check.exe" src\Names.cs src\check.cs || exit /b 1
"%TEMP%\othela-check.exe" || exit /b 1
del "%TEMP%\othela-check.exe"

%CSC% /target:winexe /out:dist\Othela.exe /win32icon:assets\othela.ico /win32manifest:src\app.manifest ^
  /lib:"%NET%\WPF" /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:"%NET%\System.Xaml.dll" ^
  /res:src\Window.xaml,Window.xaml src\Names.cs src\App.cs || exit /b 1
echo Built dist\Othela.exe
