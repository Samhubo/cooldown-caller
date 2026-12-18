@echo off
cd /d "%~dp0"
set F=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
set W=%WINDIR%\System32\WinMetadata
"%F%\csc.exe" /nologo /target:winexe /win32icon:app.ico /optimize /out:CooldownCaller.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:"%F%\WPF\System.Speech.dll" /r:"%F%\System.Runtime.dll" /r:"%F%\System.Runtime.WindowsRuntime.dll" /r:"%F%\System.Runtime.InteropServices.WindowsRuntime.dll" /r:"%W%\Windows.Foundation.winmd" /r:"%W%\Windows.Graphics.winmd" /r:"%W%\Windows.Media.winmd" /r:"%W%\Windows.Storage.winmd" /r:"%W%\Windows.Globalization.winmd" /r:"%W%\Windows.Security.winmd" CooldownCaller.cs Version.cs
