@echo off
cd /d "%~dp0"
rem Compila Radar PC y su instalador con el compilador que ya trae Windows (sin instalar nada)
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist build mkdir build

rem ---- Clave de Google para sincronizar las notas (opcional): el archivo .json que se baja de Google, guardado en privado\
set CLAVEG=
for %%F in (privado\client_secret*.json) do copy /y "%%F" privado\clave-google.txt >nul
if exist privado\clave-google.txt set CLAVEG=/resource:privado\clave-google.txt,clave-google
if not defined CLAVEG echo Aviso: sin la clave de Google en la carpeta privado, esta version no sincroniza las notas.

echo [1/3] Compilando RadarPC.exe...
"%CSC%" /nologo /target:winexe /optimize+ /win32icon:radar.ico /win32manifest:RadarPC.manifest /resource:bindi.jpg,bindi.jpg /resource:fondo-juego.jpg,fondo-juego.jpg /resource:fondo-gris.jpg,fondo-gris.jpg %CLAVEG% /out:build\RadarPC.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:System.Data.dll /r:System.Web.Extensions.dll /r:System.Management.dll /r:System.Security.dll src\*.cs
if errorlevel 1 goto error
copy /y RadarPC.exe.config build\ >nul

echo [2/3] Empaquetando archivos para el instalador...
if exist build\paquete rmdir /s /q build\paquete
mkdir build\paquete
copy /y build\RadarPC.exe build\paquete\ >nul
copy /y build\RadarPC.exe.config build\paquete\ >nul
xcopy /e /i /q /y terceros\lhm build\paquete\lhm >nul
xcopy /e /i /q /y terceros\presentmon build\paquete\presentmon >nul
if exist build\payload.zip del /q build\payload.zip
powershell -NoProfile -ExecutionPolicy Bypass -Command "Compress-Archive -Path 'build\paquete\*' -DestinationPath 'build\payload.zip' -Force"
if errorlevel 1 goto error

echo [3/3] Compilando RadarPCSetup.exe...
"%CSC%" /nologo /target:winexe /optimize+ /win32icon:radar.ico /win32manifest:setup\Setup.manifest /resource:build\payload.zip,payload.zip /resource:logo.png,logo.png /out:build\RadarPCSetup.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Management.dll /r:System.Web.Extensions.dll setup\Setup.cs src\Publicado.cs src\BindiDibujo.cs

rem ---- Firma digital (opcional): si existe privado\firma.pfx se firman los dos .exe
if exist privado\firma.pfx (
  set SIGNTOOL=
  for /f "delims=" %%S in ('dir /b /s "%ProgramFiles(x86)%\Windows Kits\10\bin\*signtool.exe" 2^>nul ^| findstr /i x64') do set SIGNTOOL=%%S
  if defined SIGNTOOL (
    echo Firmando los ejecutables...
    "%SIGNTOOL%" sign /f privado\firma.pfx /p "%FIRMA_CLAVE%" /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 build\RadarPC.exe build\RadarPCSetup.exe
  ) else echo No encontre signtool.exe: instala el Windows SDK para firmar.
)
if errorlevel 1 goto error
rmdir /s /q build\paquete
del /q build\payload.zip

echo.
echo Listo:
echo   build\RadarPC.exe        (version portable)
echo   build\RadarPCSetup.exe   (instalador para compartir)
pause
exit /b 0

:error
echo.
echo Hubo errores al compilar.
pause
exit /b 1
