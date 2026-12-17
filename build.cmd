@echo off
rem Build RdpPicker.exe with the .NET Framework compiler that ships with Windows
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /codepage:65001 /optimize+ /win32icon:RdpPicker.ico ^
  /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:RdpPicker.exe RdpPicker.cs
