@echo off
rem Builds the six supplied flags from their letters and compares them with the drawings, in dist\rebuilt.
rem data\flags.json is left out on purpose: without it, code that asks for a saved drawing stops with an error.
setlocal
cd /d "%~dp0"
set NET=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
"%NET%\csc.exe" /nologo /codepage:65001 /optimize+ /out:"%TEMP%\othela-rebuild.exe" /main:Rebuild /r:System.Web.Extensions.dll /r:System.IO.Compression.dll ^
 /res:data\catalog.json,catalog.json /res:data\settings.json,settings.json /res:data\variety.json,variety.json /res:data\letters.txt,letters.txt ^
 /lib:"%NET%\WPF" /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:"%NET%\System.Xaml.dll" ^
 src\Names.cs src\Rules.cs src\Tile.cs src\Emblem.cs src\Heraldry.cs src\Fitted.cs src\Whirl.cs src\App.cs src\Update.cs src\rebuild.cs || exit /b 1
"%TEMP%\othela-rebuild.exe" dist\rebuilt %* || exit /b 1
del "%TEMP%\othela-rebuild.exe"
