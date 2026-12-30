@echo off
rem Draws the comparison of the Atanari flags in dist\flags. "flags catalog" measures every name, which takes about an hour.
setlocal
cd /d "%~dp0"
set NET=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
"%NET%\csc.exe" /nologo /codepage:65001 /optimize+ /out:"%TEMP%\othela-flags.exe" /main:Flags /r:System.Web.Extensions.dll /r:System.IO.Compression.dll ^
  /res:data\catalog.json,catalog.json /res:data\settings.json,settings.json /res:data\variety.json,variety.json /res:data\letters.txt,letters.txt /res:data\flags.json,flags.json ^
  /lib:"%NET%\WPF" /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:"%NET%\System.Xaml.dll" ^
  src\Names.cs src\Rules.cs src\Tile.cs src\Emblem.cs src\Heraldry.cs src\Fitted.cs src\Whirl.cs src\App.cs src\Update.cs src\flags.cs || exit /b 1
"%TEMP%\othela-flags.exe" dist\flags %1 || exit /b 1
del "%TEMP%\othela-flags.exe"
