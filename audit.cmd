@echo off
rem Looks for joints like a swastika in the flag of every name in the catalog, in dist\audit. Takes one to two hours.
setlocal
cd /d "%~dp0"
set NET=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
"%NET%\csc.exe" /nologo /codepage:65001 /optimize+ /out:"%TEMP%\othela-audit.exe" /main:Audit /r:System.Web.Extensions.dll /r:System.IO.Compression.dll ^
 /res:data\catalog.json,catalog.json /res:data\settings.json,settings.json /res:data\variety.json,variety.json /res:data\letters.txt,letters.txt ^
 /lib:"%NET%\WPF" /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:"%NET%\System.Xaml.dll" ^
 src\Names.cs src\Rules.cs src\Tile.cs src\Emblem.cs src\Heraldry.cs src\Fitted.cs src\Whirl.cs src\App.cs src\Update.cs src\audit.cs || exit /b 1
"%TEMP%\othela-audit.exe" dist\audit %* || exit /b 1
del "%TEMP%\othela-audit.exe"
