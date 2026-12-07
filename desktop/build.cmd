@echo off
setlocal
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
"%CSC%" /nologo /target:winexe /codepage:65001 /out:LyricsTranslator.exe ^
  /reference:System.Windows.Forms.dll ^
  /reference:System.Drawing.dll ^
  /reference:System.Net.Http.dll ^
  /reference:System.Web.Extensions.dll ^
  /reference:System.Runtime.Serialization.dll ^
  LyricsTranslator.cs
if errorlevel 1 exit /b 1
echo Built %CD%\LyricsTranslator.exe
