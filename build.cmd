@echo off
rem Builds dist\Othela.exe with the C# compiler that ships with Windows. Nothing to install.
setlocal
cd /d "%~dp0"
set NET=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
set CSC="%NET%\csc.exe" /nologo /codepage:65001 /optimize+ /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /res:data\catalog.json,catalog.json /res:data\settings.json,settings.json /res:data\variety.json,variety.json /res:data\letters.txt,letters.txt /res:data\rules.json,rules.json /res:data\flags.json,flags.json ^
  /lib:"%NET%\WPF" /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:"%NET%\System.Xaml.dll"
if not exist dist mkdir dist

%CSC% /out:"%TEMP%\othela-check.exe" /main:Check src\Names.cs src\Rules.cs src\Tile.cs src\Emblem.cs src\Heraldry.cs src\Fitted.cs src\Whirl.cs src\App.cs src\Update.cs src\flags.cs src\rebuild.cs src\check.cs || exit /b 1
rem The checks also pack the typefaces the way WPF expects them.
"%TEMP%\othela-check.exe" "%TEMP%\Othela.g.resources" assets\fonts || exit /b 1
del "%TEMP%\othela-check.exe"

%CSC% /target:winexe /out:dist\Othela.exe /win32icon:assets\othela.ico /win32manifest:src\app.manifest ^
  /res:"%TEMP%\Othela.g.resources",Othela.g.resources /res:src\Window.xaml,Window.xaml src\Names.cs src\Rules.cs src\Tile.cs src\Emblem.cs src\Heraldry.cs src\Fitted.cs src\Whirl.cs src\App.cs src\Update.cs || exit /b 1
del "%TEMP%\Othela.g.resources"
echo Built dist\Othela.exe
